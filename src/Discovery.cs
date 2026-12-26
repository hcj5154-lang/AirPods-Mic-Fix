using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

internal sealed class DevicePair {
    public readonly string Mic, Headphones, Name;

    public DevicePair(string mic, string headphones, string name) {
        Mic = mic;
        Headphones = headphones;
        Name = name;
    }
}

// Only endpoint metadata is inspected. Nothing here opens a capture stream.
internal static class Discovery {
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct PropertyKey {
        public Guid Format;
        public uint Number;
        public PropertyKey(string format, uint number) {
            Format = new Guid(format);
            Number = number;
        }
    }

    // PROPVARIANT has an eight-byte header and a union large enough for two pointers.
    [StructLayout(LayoutKind.Sequential)]
    struct Value {
        public ushort Type, Reserved1, Reserved2, Reserved3;
        public IntPtr Data, Other;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out Value value);
    }

    [DllImport("ole32.dll")]
    static extern int PropVariantClear(ref Value value);

    static readonly PropertyKey Friendly = new PropertyKey("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
    static readonly PropertyKey DeviceInterface = new PropertyKey("026e516e-b814-414b-83cd-856d6fef4822", 2);
    static readonly PropertyKey Container = new PropertyKey("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c", 2);
    // Some Windows Bluetooth drivers expose the profile name only on the audio endpoint.
    static readonly PropertyKey Profile = new PropertyKey("b3f8fa53-0004-438e-9003-51a46e139bfc", 6);
    static readonly Guid ComputerContainer = new Guid("00000000-0000-0000-ffff-ffffffffffff");
    static readonly Regex Model = new Regex(@"AirPods(?:\s*(Pro|Max))?(?![a-z])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex Suffix = new Regex(
        @"(?:^|[\s-]+)(?:hands[\s-]*free(?:\s+ag)?(?:\s+audio)?|stereo|免提(?:音频)?|立体声)\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static void Release(object obj) {
        if (obj != null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj);
    }

    static string Read(IPropertyStore store, PropertyKey key) {
        Value value = new Value();
        try {
            if (store.GetValue(ref key, out value) != 0 || value.Data == IntPtr.Zero) return "";
            if (value.Type == 31) return Marshal.PtrToStringUni(value.Data) ?? ""; // VT_LPWSTR
            if (value.Type == 8) return Marshal.PtrToStringBSTR(value.Data) ?? "";
            if (value.Type == 72) return Marshal.PtrToStructure(value.Data, typeof(Guid)).ToString();
            return "";
        } finally { PropVariantClear(ref value); }
    }

    static string Normalize(string name) {
        if (String.IsNullOrWhiteSpace(name)) return "";
        string text = Regex.Replace(name.Trim(), @"\s+", " ");
        if (!Model.IsMatch(text)) return "";
        // Extract the device from localized labels such as "Headphones (AirPods Pro)".
        int open = text.IndexOfAny(new char[] {'(', '（'});
        if (open > 0 && !Model.IsMatch(text.Substring(0, open)) &&
            (text.EndsWith(")") || text.EndsWith("）"))) {
            text = text.Substring(open + 1, text.Length - open - 2).Trim();
        }
        return Suffix.Replace(text, "").Trim();
    }

    internal sealed class Endpoint {
        internal readonly string Id, Key;
        internal readonly Guid Group;
        // Bit 0: console, bit 1: multimedia, bit 2: communications.
        internal int Defaults;

        internal Endpoint(string id, Guid container, string deviceInterface, string friendly, string profile) {
            Id = id;
            Group = container == ComputerContainer ? Guid.Empty : container;
            Key = Normalize(deviceInterface);
            if (Key.Length == 0) Key = Normalize(profile);
            if (Key.Length == 0) Key = Normalize(friendly);
        }
    }

    static Endpoint Describe(IDevice device) {
        string id;
        int state;
        if (device.GetState(out state) != 0 || state != 1 ||
            device.GetId(out id) != 0 || String.IsNullOrEmpty(id)) return null;
        IntPtr raw = IntPtr.Zero;
        IPropertyStore store = null;
        try {
            if (device.OpenPropertyStore(0, out raw) != 0 || raw == IntPtr.Zero) return null;
            store = (IPropertyStore)Marshal.GetObjectForIUnknown(raw);
            Guid container;
            Guid.TryParse(Read(store, Container), out container);
            var item = new Endpoint(id, container, Read(store, DeviceInterface),
                                    Read(store, Friendly), Read(store, Profile));
            return item.Key.Length == 0 ? null : item;
        } finally {
            Release(store);
            if (raw != IntPtr.Zero) Marshal.Release(raw);
        }
    }

    static List<Endpoint> Active(IDeviceEnumerator en, int flow) {
        var list = new List<Endpoint>();
        IDeviceCollection group = null;
        try {
            uint count;
            if (en.EnumAudioEndpoints(flow, 1, out group) != 0 || group == null ||
                group.GetCount(out count) != 0) return list;
            for (uint i = 0; i < count; i++) {
                IDevice device = null;
                try {
                    if (group.Item(i, out device) != 0 || device == null) continue;
                    var item = Describe(device);
                    if (item != null) list.Add(item);
                } finally { Release(device); }
            }
        } finally { Release(group); }
        return list;
    }

    static void MarkDefaults(IDeviceEnumerator en, int flow, List<Endpoint> list) {
        for (int role = 0; role < 3; role++) {
            IDevice device = null;
            try {
                string id;
                if (en.GetDefaultAudioEndpoint(flow, role, out device) != 0 || device == null ||
                    device.GetId(out id) != 0) continue;
                foreach (var item in list)
                    if (String.Equals(id, item.Id, StringComparison.OrdinalIgnoreCase))
                        item.Defaults |= 1 << role;
            } finally { Release(device); }
        }
    }

    internal static DevicePair Choose(IList<Endpoint> mics, IList<Endpoint> outputs) {
        DevicePair selected = null;
        int best = -1;
        foreach (var mic in mics) foreach (var output in outputs) {
            if (mic.Key.Length == 0 || output.Key.Length == 0 || mic.Id == output.Id) continue;
            bool grouped = mic.Group != Guid.Empty && output.Group != Guid.Empty;
            if (grouped) {
                if (mic.Group != output.Group) continue;
            } else if (!String.Equals(mic.Key, output.Key, StringComparison.OrdinalIgnoreCase)) {
                continue;
            }
            int score = grouped ? 1 : 0;
            if ((mic.Defaults & output.Defaults) != 0) score += 2;
            if (score < best) continue;
            if (score == best) { selected = null; continue; }
            best = score;
            // Keep personalized Bluetooth names inside the matching routine.
            string model = Model.Match(output.Key).Groups[1].Value;
            string label = model.Equals("Pro", StringComparison.OrdinalIgnoreCase) ? "AirPods Pro" :
                           model.Equals("Max", StringComparison.OrdinalIgnoreCase) ? "AirPods Max" : "AirPods";
            selected = new DevicePair(mic.Id, output.Id, label);
        }
        return selected;
    }

    public static DevicePair Find(IDeviceEnumerator en) {
        if (en == null) return null;
        try {
            var outputs = Active(en, 0);
            if (outputs.Count == 0) return null;
            var mics = Active(en, 1);
            if (mics.Count == 0) return null;
            if (outputs.Count > 1 || mics.Count > 1) {
                MarkDefaults(en, 0, outputs);
                MarkDefaults(en, 1, mics);
            }
            return Choose(mics, outputs);
        } catch (COMException) { return null; }
    }
}
