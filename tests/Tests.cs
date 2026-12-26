using System;

internal static class Tests {
    static void Assert(bool ok, string label) {
        if (!ok) throw new Exception("Failed: " + label);
        Console.WriteLine("OK " + label);
    }
    public static int Main(string[] args) {
        using (var c = new MissingDefaults()) {
            Assert(!c.Ready(0,true) && !c.Ready(750,true) && !c.Ready(1000,false), "ignore short loss");
            Assert(!c.Ready(2000,true) && !c.Ready(2750,true) && c.Ready(3500,true), "wait for repeated detection");
            Assert(!c.Ready(4000,true) && !c.Ready(12000,true), "no rapid changes");
            Assert(!c.Ready(20000,true) && c.Ready(21500,true) && !c.Ready(37000,true)
                && c.Ready(38500,true) && !c.Ready(70000,true) && !c.Ready(72000,true), "back off after repeated failures");
            Assert(!c.TryRestore(null,delegate { return false; }), "respect pause");
            Assert(!c.Eligible(null), "no pair, no action");
        }
        var pair = new DevicePair("mic", "render", "AirPods");
        Assert(AirPodsTray.SamePair(pair, new DevicePair("MIC", "RENDER", "AirPods")), "unchanged pair");
        Assert(!AirPodsTray.SamePair(pair, new DevicePair("mic", "replacement", "AirPods")), "changed playback endpoint");
        Assert(!AirPodsTray.SamePair(pair, null), "disconnection");
        return DiscoveryTests.Main(args);
    }
}
