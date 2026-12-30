using System;
using System.Runtime.InteropServices;
using System.Threading;

// Listens to what the PC is playing (WASAPI loopback) and turns it into 64 bands, bass to treble.
// Nothing is recorded or stored: only the band levels leave this class.
class Som
{
    const int N = 4096, BANDS = 64;
    readonly Action<string> send;
    readonly float[] ring = new float[N];
    int head;
    volatile bool stop;
    public volatile bool Paused;

    public Som(Action<string> send)
    {
        this.send = send;
        new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "som" }.Start();
    }
    public void Stop() { stop = true; }

    void Run()
    {
        while (!stop) { try { Listen(); } catch { } Thread.Sleep(1000); } // no device, or it was unplugged: try again
    }

    void Listen()
    {
        var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDevice dev; Check(en.GetDefaultAudioEndpoint(0, 1, out dev));
        string id; Check(dev.GetId(out id));
        var iid = typeof(IAudioClient).GUID; object o;
        Check(dev.Activate(ref iid, 23, IntPtr.Zero, out o));
        var ac = (IAudioClient)o; IntPtr fmt; Check(ac.GetMixFormat(out fmt));
        IAudioCaptureClient cap = null;
        try
        {
            int ch = Marshal.ReadInt16(fmt, 2), rate = Marshal.ReadInt32(fmt, 4), bits = Marshal.ReadInt16(fmt, 14);
            if (bits != 32) throw new NotSupportedException();
            var none = Guid.Empty;
            Check(ac.Initialize(0, 0x20000 /* loopback */, 2000000, 0, fmt, ref none));
            var ic = typeof(IAudioCaptureClient).GUID; Check(ac.GetService(ref ic, out o)); cap = (IAudioCaptureClient)o;
            Check(ac.Start());
            var edges = new double[BANDS + 1];
            for (int i = 0; i <= BANDS; i++) edges[i] = 32 * Math.Pow(16000.0 / 32, i / (double)BANDS);
            float[] buf = new float[0]; int since = 0, hop = rate / 60; int look = Environment.TickCount;
            while (!stop)
            {
                uint n; Check(cap.GetNextPacketSize(out n));
                if (n == 0)
                {
                    Thread.Sleep(5);
                    if (Environment.TickCount - look > 1000) // the user may have switched to a headset
                    {
                        look = Environment.TickCount; IMMDevice d2; string id2;
                        if (en.GetDefaultAudioEndpoint(0, 1, out d2) != 0) return;
                        d2.GetId(out id2); Marshal.ReleaseComObject(d2); if (id2 != id) return;
                    }
                    continue;
                }
                IntPtr data; uint frames, flags; ulong a, b;
                Check(cap.GetBuffer(out data, out frames, out flags, out a, out b));
                bool silent = (flags & 2) != 0; int len = (int)frames * ch;
                if (!silent) { if (buf.Length < len) buf = new float[len]; Marshal.Copy(data, buf, 0, len); }
                Check(cap.ReleaseBuffer(frames));
                for (int f = 0; f < frames; f++)
                {
                    float x = 0; if (!silent) { x = buf[f * ch]; if (ch > 1) x = (x + buf[f * ch + 1]) / 2; }
                    ring[head] = x; head = (head + 1) % N;
                    if (++since >= hop) { since = 0; if (!Paused) Bands(rate, edges); }
                }
            }
        }
        finally
        {
            try { ac.Stop(); } catch { }
            Marshal.FreeCoTaskMem(fmt); if (cap != null) Marshal.ReleaseComObject(cap);
            Marshal.ReleaseComObject(ac); Marshal.ReleaseComObject(dev); Marshal.ReleaseComObject(en);
        }
    }

    static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

    readonly double[] slow = new double[N / 2], fast = new double[N / 2], re = new double[N], im = new double[N];
    readonly char[] text = new char[BANDS * 2]; int quiet;
    void Bands(int rate, double[] edges)
    {
        float top = 0; for (int i = 0; i < N; i++) top = Math.Max(top, Math.Abs(ring[i]));
        if (top < 1e-4f) { if (++quiet > 3) return; } else quiet = 0; // silence: say it a few times, then rest
        Spectrum(N, slow); Spectrum(1024, fast); // long window tells low notes apart, short one reacts at once to the rest
        for (int k = 0; k < BANDS; k++)
        {
            double lo = edges[k], hi = edges[k + 1], mid = Math.Sqrt(lo * hi), w = Math.Min(1, Math.Max(0, (mid - 150) / 250));
            double v = Peak(slow, rate, lo, hi) * (1 - w) + (w > 0 ? Peak(fast, rate, lo, hi) * w : 0);
            v *= Math.Pow(mid / 60, 0.45); // music has far less energy in the treble: even it out so every bar moves
            int q = (int)(4095 * Math.Min(1, v)); text[k * 2] = (char)(48 + q / 64); text[k * 2 + 1] = (char)(48 + q % 64);
        }
        send(new string(text));
    }
    static double Peak(double[] m, int rate, double lo, double hi)
    {
        double s = (double)N / rate, a = lo * s, b = hi * s; int i0 = (int)Math.Ceiling(a), i1 = Math.Min(m.Length - 2, (int)b);
        double c = (a + b) / 2; int j = Math.Min(m.Length - 2, (int)c); double best = m[j] + (m[j + 1] - m[j]) * (c - j);
        for (int i = i0; i <= i1; i++) if (m[i] > best) best = m[i];
        return best;
    }
    void Spectrum(int win, double[] outp) // newest `win` samples, zero padded to N
    {
        for (int i = 0; i < N; i++) { im[i] = 0; re[i] = i < win ? ring[(head - win + i + N * 2) % N] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / win)) : 0; }
        for (int i = 1, j = 0; i < N; i++) { int bit = N >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; } }
        for (int len = 2; len <= N; len <<= 1)
        {
            double an = -2 * Math.PI / len, wr = Math.Cos(an), wi = Math.Sin(an);
            for (int i = 0; i < N; i += len)
            {
                double cr = 1, ci = 0;
                for (int k = 0, h = len / 2; k < h; k++)
                {
                    int p = i + k, q = p + h; double xr = re[q] * cr - im[q] * ci, xi = re[q] * ci + im[q] * cr;
                    re[q] = re[p] - xr; im[q] = im[p] - xi; re[p] += xr; im[p] += xi;
                    double t = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = t;
                }
            }
        }
        for (int i = 0; i < outp.Length; i++) outp[i] = Math.Sqrt(re[i] * re[i] + im[i] * im[i]) * 4 / win;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int f, int m, out IntPtr c); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int a, out IntPtr p);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int mode, int flags, long dur, long period, IntPtr fmt, ref Guid session);
        [PreserveSig] int GetBufferSize(out uint n);
        [PreserveSig] int GetStreamLatency(out long l);
        [PreserveSig] int GetCurrentPadding(out uint n);
        [PreserveSig] int IsFormatSupported(int mode, IntPtr fmt, out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr fmt);
        [PreserveSig] int GetDevicePeriod(out long a, out long b);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr h);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong pos, out ulong qpc);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint n);
    }
}
