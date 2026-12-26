using System;
using System.Runtime.InteropServices;
using Endpoint = Discovery.Endpoint;

// Build with the application sources and /target:exe /main:DiscoveryTests.
// The default tests use synthetic labels. --live checks endpoint metadata only.
internal static class DiscoveryTests {
    static void Check(bool condition, string description) {
        if (!condition) throw new Exception("Failed: " + description);
    }

    public static int Main(string[] args) {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var mic = new Endpoint("a", first, "", "Headset (AirPods Pro Hands-Free AG Audio)", "");
        var speaker = new Endpoint("b", first, "AIRPODS PRO", "", "");
        var other = new Endpoint("c", second, "AirPods Pro", "", "");
        var noId = new Endpoint("d", Guid.Empty, "", "耳机 (AirPods Pro)", "");
        var alt = new Endpoint("e", Guid.Empty, "", "", "airpods pro hands-free");
        var unrelated = new Endpoint("f", Guid.Empty, "Other headset", "", "");
        var different = new Endpoint("g", Guid.Empty, "AirPods Pro 2", "", "");
        Check(Discovery.Choose(new[]{mic},new[]{speaker}).Name == "AirPods Pro", "container pair");
        Check(Discovery.Choose(new[]{mic},new[]{other}) == null, "conflicting containers");
        Check(Discovery.Choose(new[]{alt},new[]{noId}).Headphones == "d", "profile suffix");
        Check(Discovery.Choose(new[]{mic},new[]{noId}).Mic == "a", "localized labels");
        Check(Discovery.Choose(new[]{mic},new[]{different}) == null, "distinct names");
        Check(Discovery.Choose(new[]{mic},new[]{unrelated}) == null, "non-AirPods");
        Check(Discovery.Choose(new[]{mic},new Endpoint[0]) == null, "disconnected");
        Check(Discovery.Choose(new[]{alt},new[]{speaker,other}) == null, "ambiguous");
        var secondMic = new Endpoint("h", second, "AirPods Pro", "", "");
        Check(Discovery.Choose(new[]{mic,secondMic},new[]{speaker,other}) == null, "two pairs");
        secondMic.Defaults = other.Defaults = 1;
        Check(Discovery.Choose(new[]{mic,secondMic},new[]{speaker,other}).Mic == "h", "shared default");
        mic.Defaults = speaker.Defaults = 4;
        Check(Discovery.Choose(new[]{mic,secondMic},new[]{speaker,other}) == null, "split defaults");
        Console.WriteLine("Discovery checks passed.");
        if (args.Length == 1 && args[0] == "--live") {
            var en = (IDeviceEnumerator)new DeviceEnumerator();
            try {
                var pair = Discovery.Find(en);
                Console.WriteLine(pair == null ? "No unique pair." : "Pair found: " + pair.Name);
                if (pair == null) return 2;
            } finally { Marshal.ReleaseComObject(en); }
        }
        return 0;
    }
}
