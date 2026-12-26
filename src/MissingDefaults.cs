using System;
using System.Runtime.InteropServices;

internal sealed class MissingDefaults : IDisposable {
    const int NoDevice = unchecked((int)0x80070490);
    IDeviceEnumerator en;
    long first = -1, retryAfter;
    int retries;
    long lastAttempt = -1;

    static void Drop(object c) { if (c != null && Marshal.IsComObject(c)) Marshal.ReleaseComObject(c); }
    bool IsMissing(int f, int r) {
        IDevice d = null;
        try { return en.GetDefaultAudioEndpoint(f, r, out d) == NoDevice; }
        finally { Drop(d); }
    }
    bool OnlyDevice(int f, string wanted) {
        IDeviceCollection set = null; IDevice d = null;
        try {
            uint n; string id; int state;
            return en.EnumAudioEndpoints(f,1,out set)==0 && set.GetCount(out n)==0 && n==1 &&
                set.Item(0,out d)==0 && d.GetState(out state)==0 && state==1 &&
                d.GetId(out id)==0 && String.Equals(wanted,id,StringComparison.OrdinalIgnoreCase);
        } finally { Drop(d); Drop(set); }
    }
    public bool Eligible(DevicePair pair) {
        if (pair == null) return false;
        if (en == null) en = (IDeviceEnumerator)new DeviceEnumerator();
        if (!IsMissing(0,0) || !IsMissing(1,0)) return false;
        if (!OnlyDevice(0,pair.Headphones) || !OnlyDevice(1,pair.Mic)) return false;
        for(int f=0; f<=1; ++f)
            for(int role=1; role<=2; ++role)
                if (!IsMissing(f,role)) return false;
        return true;
    }
    public bool Ready(long now, bool eligible) {
        if (!eligible || now < retryAfter) { first=-1; return false; }
        if (first<0) { first=now; return false; }
        if (now-first<1200) return false;
        first=-1;
        if (lastAttempt<0 || now-lastAttempt>120000) retries=0;
        lastAttempt=now;
        retryAfter=now+(++retries>=3 ? 180000 : 15000);
        return true;
    }
    public bool TryRestore(DevicePair pair, Func<bool> allowed) {
        if (!allowed() || !Eligible(pair)) return false;
        // Only reselect console playback. Windows may also restore the other roles.
        // IPolicyConfig is undocumented. Failure leaves normal playback support intact.
        var p=(IOutputPolicy)new OutputPolicy();
        try {
            if (!allowed() || !Eligible(pair)) return false;
            return p.SetDefaultEndpoint(pair.Headphones,0) == 0;
        } finally { Drop(p); }
    }
    public void Dispose() { first=-1; Drop(en); en=null; }
}
