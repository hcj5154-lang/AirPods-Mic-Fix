using System;
using System.Runtime.InteropServices;

internal sealed class AirPodsAudio : IDisposable {
    const uint Silent = 2; // AUDCLNT_BUFFERFLAGS_SILENT
    const uint NoPersist = 0x00080000; // AUDCLNT_STREAMFLAGS_NOPERSIST
    IDeviceEnumerator devices;
    ISharedAudioClient player;
    IRenderClient writer;
    uint capacity;
    public bool Playing { get { return writer != null; } }

    static void Release(object obj) {
        if (obj != null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj);
    }

    public DevicePair Detect() {
        if (devices == null) devices = (IDeviceEnumerator)new DeviceEnumerator();
        return Discovery.Find(devices);
    }

    IDevice ActiveDevice(string id) {
        if (devices == null) devices = (IDeviceEnumerator)new DeviceEnumerator();
        IDevice device;
        int hr = devices.GetDevice(id, out device);
        if (hr < 0) {
            if (hr == unchecked((int)0x80070490)) return null;
            Marshal.ThrowExceptionForHR(hr);
        }
        try {
            int state;
            Marshal.ThrowExceptionForHR(device.GetState(out state));
            if (state != 1) return null;
            string actual;
            Marshal.ThrowExceptionForHR(device.GetId(out actual));
            if (!String.Equals(id, actual, StringComparison.OrdinalIgnoreCase)) return null;
            var result = device;
            device = null;
            return result;
        } finally { Release(device); }
    }

    // Inspect the session states on the capture endpoint, without opening a recording stream.
    public bool? MicBusy(DevicePair pair) {
        var mic = ActiveDevice(pair.Mic);
        if (mic == null) return null;
        object manager = null;
        ISessionList sessions = null;
        try {
            Guid iid = typeof(ISessionMgr).GUID;
            Marshal.ThrowExceptionForHR(mic.Activate(ref iid, 23, IntPtr.Zero, out manager));
            ((ISessionMgr)manager).GetSessionEnumerator(out sessions);
            int count;
            sessions.GetCount(out count);
            for (int i=0; i<count; ++i) {
                IControl control = null;
                try {
                    sessions.GetSession(i, out control);
                    int state;
                    control.GetState(out state);
                    if (state == 1) return true;
                } finally { Release(control); }
            }
            return false;
        } finally { Release(sessions); Release(manager); Release(mic); }
    }

    public bool Start(DevicePair pair) {
        if (Playing) return true;
        var output = ActiveDevice(pair.Headphones);
        if (output == null) return false;
        try {
            object obj;
            Guid iid = typeof(ISharedAudioClient).GUID;
            Marshal.ThrowExceptionForHR(output.Activate(ref iid, 23, IntPtr.Zero, out obj));
            player = (ISharedAudioClient)obj;
            IntPtr format;
            player.GetMixFormat(out format);
            try { player.Initialize(0, NoPersist, 2500000, 0, format, IntPtr.Zero); }
            finally { Marshal.FreeCoTaskMem(format); }
            player.GetBufferSize(out capacity);
            iid = typeof(IRenderClient).GUID;
            player.GetService(ref iid, out obj);
            writer = (IRenderClient)obj;
            Fill();
            player.Start();
            return true;
        } catch { Stop(); throw; }
        finally { Release(output); }
    }

    public void Fill() {
        if (!Playing) return;
        uint used;
        player.GetCurrentPadding(out used);
        if (used >= capacity) return;
        IntPtr unused;
        writer.GetBuffer(capacity-used, out unused);
        // WASAPI generates silence. No volume or mute state changes.
        writer.ReleaseBuffer(capacity-used, Silent);
    }

    public void Stop() {
        try { if (player != null) player.Stop(); } catch (COMException) { }
        finally {
            Release(writer); writer = null;
            Release(player); player = null;
        }
    }

    public void Dispose() {
        Stop(); Release(devices); devices = null;
    }
}
