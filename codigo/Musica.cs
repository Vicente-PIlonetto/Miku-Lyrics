using System;
using System.Collections.Generic;
using Windows.Foundation;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

// Reads the song Windows says is playing (Spotify, browser, any player) and presses its buttons.
class Musica
{
    readonly Action<Dictionary<string, object>> send;
    GlobalSystemMediaTransportControlsSessionManager mgr;
    Session cur;
    string title = null, artist = "", album = "", thumbKey = "";
    DateTime changed = DateTime.MinValue, lastProps = DateTime.MinValue, lastSent = DateTime.MinValue;
    bool lastPlaying, resend; double lastDur;
    volatile bool stop;

    public Musica(Action<Dictionary<string, object>> send) { this.send = send; Task.Run((Func<Task>)Loop); }
    public void Stop() { stop = true; }
    public void Resend() { resend = true; }

    async Task Loop()
    {
        while (!stop)
        {
            try
            {
                if (mgr == null) mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().Wait_();
                await Look();
            }
            catch { cur = null; } // the player closed in the middle of a question: look again
            await Task.Delay(250);
        }
    }

    static bool Playing(Session s) { try { return s.GetPlaybackInfo().PlaybackStatus == Status.Playing; } catch { return false; } }

    async Task Look()
    {
        var s = mgr.GetCurrentSession();
        if (s == null || !Playing(s)) s = mgr.GetSessions().FirstOrDefault(Playing) ?? s;
        bool again = resend; resend = false; if (again) thumbKey = "";
        cur = s; var now = DateTime.UtcNow;
        if (s == null)
        {
            if (title != "" || again) { title = ""; artist = album = thumbKey = ""; Emit("Nada tocando", "", "", false, 0, 0, ""); }
            return;
        }
        string thumb = null; bool fresh = false;
        if (again || now - lastProps > TimeSpan.FromMilliseconds(now - changed < TimeSpan.FromSeconds(5) ? 500 : 750))
        {
            lastProps = now;
            var p = await s.TryGetMediaPropertiesAsync().Wait_();
            string ar = string.IsNullOrEmpty(p.Artist) ? p.AlbumArtist ?? "" : p.Artist;
            fresh = p.Title != title || ar != artist;
            if (fresh && string.IsNullOrEmpty(p.Title)) return; // between two songs some players are blank for a moment
            if (fresh) { changed = now; thumbKey = ""; }
            title = p.Title; artist = ar; album = p.AlbumTitle ?? "";
            // the cover may arrive after the title, so look again during the first seconds
            if (p.Thumbnail != null && (thumbKey == "" || now - changed < TimeSpan.FromSeconds(6)))
            {
                var pic = await Picture(p.Thumbnail);
                if (pic != null) { string key = pic.Length + ":" + pic.GetHashCode(); if (key != thumbKey) { thumbKey = key; thumb = pic; } }
            }
        }
        bool playing = Playing(s); var t = s.GetTimelineProperties(); double dur = (t.EndTime - t.StartTime).TotalSeconds, pos;
        var at = t.LastUpdatedTime.UtcDateTime;
        if (at.Year < 2000) pos = t.Position.TotalSeconds;
        else if (at < changed.AddSeconds(-2) && now - changed < TimeSpan.FromSeconds(4)) pos = (now - changed).TotalSeconds; // still the position of the song before
        else pos = t.Position.TotalSeconds + (playing ? Math.Max(0, (now - at).TotalSeconds) : 0);
        if (dur > 0 && pos > dur) pos = dur;
        if (fresh || again || thumb != null || playing != lastPlaying || Math.Abs(dur - lastDur) > .5 || now - lastSent > TimeSpan.FromMilliseconds(900))
        {
            lastPlaying = playing; lastDur = dur; lastSent = now;
            Emit(title, artist, album, playing, Math.Max(0, pos), dur, thumb);
        }
    }

    void Emit(string ti, string ar, string al, bool playing, double pos, double dur, string thumb)
    {
        var m = new Dictionary<string, object> { { "t", "media" }, { "title", ti }, { "artist", ar }, { "album", al }, { "playing", playing }, { "pos", pos }, { "dur", dur },
            { "at", (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds } };
        if (thumb != null) m["thumb"] = thumb;
        send(m);
    }

    static async Task<string> Picture(Windows.Storage.Streams.IRandomAccessStreamReference r)
    {
        try
        {
            using (var s = await r.OpenReadAsync().Wait_())
            {
                if (s.Size == 0 || s.Size > 12000000) return null;
                var b = new byte[(int)s.Size];
                using (var d = new Windows.Storage.Streams.DataReader(s)) { await d.LoadAsync((uint)b.Length).Wait_(); d.ReadBytes(b); }
                string type = b.Length > 3 && b[0] == 0xFF ? "image/jpeg" : b.Length > 3 && b[0] == 0x89 ? "image/png" : b.Length > 3 && b[0] == 'R' ? "image/webp" : "image/bmp";
                return "data:" + type + ";base64," + Convert.ToBase64String(b);
            }
        }
        catch { return null; }
    }

    public async void Command(string c)
    {
        var s = cur; if (s == null) return;
        try
        {
            if (c == "toggle") await s.TryTogglePlayPauseAsync().Wait_();
            else if (c == "next") await s.TrySkipNextAsync().Wait_();
            else if (c == "prev") await s.TrySkipPreviousAsync().Wait_();
        }
        catch { }
    }
}

static class Esperar
{
    public static Task<T> Wait_<T>(this IAsyncOperation<T> op)
    {
        var t = new TaskCompletionSource<T>();
        op.Completed = (o, st) => Task.Run(() => { try { if (st == AsyncStatus.Completed) t.TrySetResult(o.GetResults()); else if (st == AsyncStatus.Error) t.TrySetException(o.ErrorCode); else t.TrySetCanceled(); } catch (Exception e) { t.TrySetException(e); } });
        return t.Task;
    }
}
