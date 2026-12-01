// KeyClick Pro - typing sounds with all packs embedded, volume control
// Compiled with .NET Framework 4 csc (C# 5 syntax only)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Resources;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Drawing;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KeyClickPro {

    static class Program {
        [STAThread]
        static void Main(string[] args) {
            if (args != null && args.Length > 0 && args[0] == "--test") {
                RunTest();
                return;
            }

            bool created;
            Mutex mutex = new Mutex(true, "KeyClickPro_SingleInstance", out created);
            if (!created) {
                MessageBox.Show("KeyClick Pro pehle se chal raha hai - tray icon (neeche right side) dekhein.", "KeyClick Pro");
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try {
                new TrayApp();
            } catch (Exception ex) {
                MessageBox.Show("Startup error: " + ex.Message, "KeyClick Pro");
                return;
            }
            Application.Run();
            GC.KeepAlive(mutex);
        }

        static void RunTest() {
            string log = Path.Combine(Path.GetTempPath(), "keyclickpro-test.txt");
            StringBuilder sb = new StringBuilder();
            try {
                var packs = PackStore.LoadEmbedded();
                sb.AppendLine("packs loaded: " + packs.Count);
                sb.AppendLine("parse errors: " + PackStore.LoadErrors.Count);
                foreach (string err in PackStore.LoadErrors) sb.AppendLine("  ERR " + err);
                Pack p = null;
                if (!packs.TryGetValue("rainy75-creamy", out p)) {
                    foreach (var kv in packs) { p = kv.Value; break; }
                }
                sb.AppendLine("test pack: " + (p == null ? "NONE" : p.Name));
                if (p == null) {
                    sb.AppendLine("NO PACKS AVAILABLE - cannot continue");
                    File.WriteAllText(log, sb.ToString(), Encoding.UTF8);
                    return;
                }
                string[] classes = new string[] { "generic", "space", "enter", "backspace", "modifier" };
                foreach (string c in classes) {
                    KeyDef def;
                    if (p.Keys.TryGetValue(c, out def) && def.Press.Count > 0) {
                        Playback.LastError = 0;
                        bool ok = Playback.Play(def.Press[0], 0.85);
                        sb.AppendLine(c + ": play=" + ok + " waveErr=" + Playback.LastError);
                        Thread.Sleep(500);
                    } else {
                        sb.AppendLine(c + ": MISSING");
                    }
                }
                Thread.Sleep(700);
                sb.AppendLine("TEST DONE");
                File.WriteAllText(log, sb.ToString(), Encoding.UTF8);
            } catch (Exception ex) {
                sb.AppendLine("ERROR: " + ex);
                File.WriteAllText(log, sb.ToString(), Encoding.UTF8);
            }
        }
    }

    // ================= Native interop =================
    static class Native {
        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
        public delegate void WaveOutProc(IntPtr hwo, uint uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll")]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public class WAVEHDR {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WAVEFORMATEX {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [DllImport("winmm.dll")]
        public static extern int waveOutOpen(out IntPtr hWaveOut, int uDeviceID, ref WAVEFORMATEX format, WaveOutProc callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")]
        public static extern int waveOutPrepareHeader(IntPtr h, WAVEHDR hdr, int size);
        [DllImport("winmm.dll")]
        public static extern int waveOutWrite(IntPtr h, WAVEHDR hdr, int size);
        [DllImport("winmm.dll")]
        public static extern int waveOutUnprepareHeader(IntPtr h, WAVEHDR hdr, int size);
        [DllImport("winmm.dll")]
        public static extern int waveOutClose(IntPtr h);
    }

    // ================= WAV utils =================
    class SoundClip {
        public byte[] Pcm;              // raw samples (data chunk)
        public Native.WAVEFORMATEX Format;
    }

    static class WavUtil {
        // Parse a full WAV file -> raw PCM + format
        public static SoundClip Parse(byte[] wav) {
            SoundClip c = new SoundClip();
            c.Pcm = new byte[0];
            c.Format = new Native.WAVEFORMATEX();
            c.Format.wFormatTag = 1;
            c.Format.nChannels = 1;
            c.Format.nSamplesPerSec = 44100;
            c.Format.wBitsPerSample = 16;
            c.Format.nBlockAlign = 2;
            c.Format.nAvgBytesPerSec = 88200;
            if (wav.Length < 44) return c;

            int pos = 12;
            while (pos + 8 <= wav.Length) {
                string id = Encoding.ASCII.GetString(wav, pos, 4);
                int len = BitConverter.ToInt32(wav, pos + 4);
                if (len < 0) break;
                if (id == "fmt " && pos + 8 + 16 <= wav.Length) {
                    c.Format.wFormatTag = BitConverter.ToUInt16(wav, pos + 8);
                    c.Format.nChannels = BitConverter.ToUInt16(wav, pos + 10);
                    c.Format.nSamplesPerSec = BitConverter.ToUInt32(wav, pos + 12);
                    c.Format.nAvgBytesPerSec = BitConverter.ToUInt32(wav, pos + 16);
                    c.Format.nBlockAlign = BitConverter.ToUInt16(wav, pos + 20);
                    c.Format.wBitsPerSample = BitConverter.ToUInt16(wav, pos + 22);
                    c.Format.cbSize = 0;
                } else if (id == "data") {
                    int off = pos + 8;
                    int take = Math.Min(len, wav.Length - off);
                    if (take > 0) {
                        c.Pcm = new byte[take];
                        Array.Copy(wav, off, c.Pcm, 0, take);
                    }
                }
                pos += 8 + len + (len % 2);
            }
            return c;
        }

        // volume scale (0..1) for 16-bit PCM, returns new array
        public static byte[] ScaleData(SoundClip clip, double vol) {
            if (vol >= 0.999) return clip.Pcm;
            byte[] r = new byte[clip.Pcm.Length];
            Buffer.BlockCopy(clip.Pcm, 0, r, 0, clip.Pcm.Length);
            if (clip.Format.wBitsPerSample != 16) return r;
            int n = r.Length / 2;
            for (int i = 0; i < n; i++) {
                int off = i * 2;
                short s = (short)(r[off] | (r[off + 1] << 8));
                int v = (int)(s * vol);
                if (v > 32767) v = 32767;
                if (v < -32768) v = -32768;
                r[off] = (byte)(v & 0xFF);
                r[off + 1] = (byte)((v >> 8) & 0xFF);
            }
            return r;
        }
    }

    // ================= Packs =================
    class KeyDef {
        public List<SoundClip> Press = new List<SoundClip>();
        public List<SoundClip> Release = new List<SoundClip>();
    }

    class Pack {
        public string Name;
        public Dictionary<string, KeyDef> Keys = new Dictionary<string, KeyDef>();
        public Random Rnd = new Random();
    }

    static class PackStore {
        public static List<string> LoadErrors = new List<string>();

        // Loads all packs embedded inside the exe
        public static Dictionary<string, Pack> LoadEmbedded() {
            var result = new Dictionary<string, Pack>();
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream("KeyClickPro.packs.resources"))
            using (ResourceReader rr = new ResourceReader(s)) {
                var files = new Dictionary<string, Dictionary<string, byte[]>>();
                foreach (DictionaryEntry e in rr) {
                    string key = (string)e.Key;
                    if (key == null || !key.StartsWith("packs/")) continue;
                    string rest = key.Substring(6);
                    int i = rest.IndexOf('/');
                    if (i < 0) continue;
                    string packName = rest.Substring(0, i);
                    string fileName = rest.Substring(i + 1);
                    Dictionary<string, byte[]> d;
                    if (!files.TryGetValue(packName, out d)) {
                        d = new Dictionary<string, byte[]>();
                        files[packName] = d;
                    }
                    d[fileName] = (byte[])e.Value;
                }

                var js = new JavaScriptSerializer();
                foreach (var kv in files) {
                    byte[] cfgBytes;
                    if (!kv.Value.TryGetValue("config.json", out cfgBytes)) continue;
                    try {
                        string json = Encoding.UTF8.GetString(cfgBytes);
                        if (json.Length > 0 && json[0] == '\uFEFF') json = json.Substring(1);
                        var root = (Dictionary<string, object>)js.DeserializeObject(json);
                        var keys = (Dictionary<string, object>)root["keys"];
                        Pack pack = new Pack();
                        pack.Name = kv.Key;
                        foreach (var kv2 in keys) {
                            KeyDef def = new KeyDef();
                            var entry = (Dictionary<string, object>)kv2.Value;
                            foreach (object fnObj in (IEnumerable)entry["press"]) {
                                string fn = (string)fnObj;
                                byte[] wb;
                                if (kv.Value.TryGetValue(fn, out wb)) def.Press.Add(WavUtil.Parse(wb));
                            }
                            foreach (object fnObj in (IEnumerable)entry["release"]) {
                                string fn = (string)fnObj;
                                byte[] wb;
                                if (kv.Value.TryGetValue(fn, out wb)) def.Release.Add(WavUtil.Parse(wb));
                            }
                            pack.Keys[kv2.Key] = def;
                        }
                        result[kv.Key] = pack;
                    } catch (Exception ex) {
                        LoadErrors.Add(kv.Key + ": " + ex.GetType().Name + " - " + ex.Message);
                    }
                }
            }
            return result;
        }
    }

    // ================= Audio playback (winmm waveOut, polyphonic) =================
    class Playback {
        public static int LastError = 0;

        IntPtr h;
        Native.WaveOutProc proc;
        GCHandle pin;
        Native.WAVEHDR hdr;
        int hdrSize;
        bool cleaned;

        public static bool Play(SoundClip clip, double vol) {
            if (clip == null || clip.Pcm == null || clip.Pcm.Length == 0) return false;
            try {
                byte[] data = WavUtil.ScaleData(clip, vol);
                Playback p = new Playback();
                return p.Start(data, clip.Format);
            } catch {
                return false;
            }
        }

        bool Start(byte[] pcm, Native.WAVEFORMATEX fmt) {
            proc = Done;
            hdrSize = Marshal.SizeOf(typeof(Native.WAVEHDR));
            IntPtr hOut;
            int err = Native.waveOutOpen(out hOut, -1, ref fmt, proc, IntPtr.Zero, 0x00030000); // WAVE_MAPPER + CALLBACK_FUNCTION
            LastError = err;
            if (err != 0) return false;
            h = hOut;
            pin = GCHandle.Alloc(pcm, GCHandleType.Pinned);
            hdr = new Native.WAVEHDR();
            hdr.lpData = pin.AddrOfPinnedObject();
            hdr.dwBufferLength = (uint)pcm.Length;
            err = Native.waveOutPrepareHeader(h, hdr, hdrSize);
            if (err != 0) { LastError = err; Cleanup(); return false; }
            err = Native.waveOutWrite(h, hdr, hdrSize);
            if (err != 0) { LastError = err; Cleanup(); return false; }
            return true;
        }

        void Done(IntPtr hwo, uint uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2) {
            if (uMsg == 0x3BD) { // WOM_DONE
                // NOTE: waveOutClose ko callback ke andar call karna deadlock karta hai -
                // is liye cleanup threadpool par bhejte hain
                ThreadPool.QueueUserWorkItem(delegate(object state) {
                    try { Cleanup(); } catch { }
                });
            }
        }

        void Cleanup() {
            if (cleaned) return;
            cleaned = true;
            if (hdr != null) {
                try { Native.waveOutUnprepareHeader(h, hdr, hdrSize); } catch { }
            }
            if (h != IntPtr.Zero) {
                try { Native.waveOutClose(h); } catch { }
                h = IntPtr.Zero;
            }
            if (pin.IsAllocated) pin.Free();
        }
    }

    // ================= Global keyboard hook =================
    class KeyboardHook {
        Native.HookProc proc;
        IntPtr hhk;
        public Action<string, bool> OnKey;

        public void Install() {
            proc = Callback;
            hhk = Native.SetWindowsHookEx(13, proc, Native.GetModuleHandle(null), 0); // WH_KEYBOARD_LL
            if (hhk == IntPtr.Zero) throw new Exception("Keyboard hook install nahi ho saka (error " + Marshal.GetLastWin32Error() + ")");
        }

        public void Uninstall() {
            if (hhk != IntPtr.Zero) {
                try { Native.UnhookWindowsHookEx(hhk); } catch { }
                hhk = IntPtr.Zero;
            }
        }

        IntPtr Callback(int code, IntPtr wParam, IntPtr lParam) {
            if (code >= 0 && OnKey != null) {
                try {
                    var k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                    int msg = wParam.ToInt32();
                    bool down = (msg == 0x100 || msg == 0x104); // WM_KEYDOWN / WM_SYSKEYDOWN
                    bool up = (msg == 0x101 || msg == 0x105);   // WM_KEYUP / WM_SYSKEYUP
                    if (down || up) {
                        string cls = Classify(k.vkCode);
                        if (cls != null) OnKey(cls, down);
                    }
                } catch { }
            }
            return Native.CallNextHookEx(hhk, code, wParam, lParam);
        }

        static string Classify(uint vk) {
            if (vk == 0x0D) return "enter";
            if (vk == 0x20) return "space";
            if (vk == 0x08) return "backspace";
            switch (vk) {
                case 0x09:   // Tab
                case 0x10:   // Shift
                case 0x11:   // Ctrl
                case 0x12:   // Alt
                case 0x14:   // CapsLock
                case 0x5B:   // LWin
                case 0x5C:   // RWin
                case 0x90:   // NumLock
                case 0x91:   // ScrollLock
                case 0xA0:   // LShift
                case 0xA1:   // RShift
                case 0xA2:   // LCtrl
                case 0xA3:   // RCtrl
                case 0xA4:   // LAlt
                case 0xA5:   // RAlt
                    return "modifier";
            }
            return "generic";
        }
    }

    // ================= Settings =================
    class Settings {
        public bool Enabled = true;
        public string Pack = "rainy75-creamy";
        public double Volume = 0.6;
        public bool AutoStart = false;

        static string Dir {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KeyClickPro"); }
        }
        static string FilePath {
            get { return Path.Combine(Dir, "settings.json"); }
        }

        public static Settings Load() {
            Settings s = new Settings();
            try {
                if (File.Exists(FilePath)) {
                    var js = new JavaScriptSerializer();
                    var d = (Dictionary<string, object>)js.DeserializeObject(File.ReadAllText(FilePath));
                    if (d.ContainsKey("enabled")) s.Enabled = (bool)d["enabled"];
                    if (d.ContainsKey("pack")) s.Pack = (string)d["pack"];
                    if (d.ContainsKey("volume")) s.Volume = Convert.ToDouble(d["volume"]);
                    if (d.ContainsKey("autostart")) s.AutoStart = (bool)d["autostart"];
                }
            } catch { }
            return s;
        }

        public void Save() {
            try {
                var js = new JavaScriptSerializer();
                var d = new Dictionary<string, object>();
                d["enabled"] = Enabled;
                d["pack"] = Pack;
                d["volume"] = Volume;
                d["autostart"] = AutoStart;
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, js.Serialize(d));
            } catch { }
        }

        public static void SetAutoStart(bool on) {
            try {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) {
                    if (on) {
                        k.SetValue("KeyClickPro", "\"" + Assembly.GetExecutingAssembly().Location + "\"");
                    } else if (k.GetValue("KeyClickPro") != null) {
                        k.DeleteValue("KeyClickPro");
                    }
                }
            } catch { }
        }
    }

    // ================= Tray application =================
    class TrayApp {
        NotifyIcon icon;
        KeyboardHook hook;
        Dictionary<string, Pack> packs;
        Settings settings;
        Thread worker;
        volatile bool running = true;
        object qLock = new object();
        Queue<KeyValuePair<string, bool>> queue = new Queue<KeyValuePair<string, bool>>();
        AutoResetEvent evt = new AutoResetEvent(false);
        Random rnd = new Random();

        ToolStripMenuItem miEnabled;
        ToolStripMenuItem miVolLabel;
        TrackBar volSlider;

        public TrayApp() {
            settings = Settings.Load();
            if (settings.Volume < 0) settings.Volume = 0.6;
            packs = PackStore.LoadEmbedded();
            if (packs.Count == 0) throw new Exception("Sound packs load nahi hue!");
            if (!packs.ContainsKey(settings.Pack)) {
                foreach (var k in packs.Keys) { settings.Pack = k; break; }
            }

            BuildMenu();

            hook = new KeyboardHook();
            hook.OnKey = Enqueue;
            hook.Install();

            worker = new Thread(WorkerLoop);
            worker.IsBackground = true;
            worker.Start();

            settings.Save();

            icon.ShowBalloonTip(2500, "KeyClick Pro", "Typing sounds ON hai - tray icon par right-click kar ke packs aur volume change karein.", ToolTipIcon.Info);
        }

        void Enqueue(string cls, bool down) {
            if (!settings.Enabled) return;
            lock (qLock) {
                queue.Enqueue(new KeyValuePair<string, bool>(cls, down));
            }
            evt.Set();
        }

        void WorkerLoop() {
            while (running) {
                evt.WaitOne(500);
                while (true) {
                    KeyValuePair<string, bool> item = new KeyValuePair<string, bool>();
                    bool have = false;
                    lock (qLock) {
                        if (queue.Count > 0) { item = queue.Dequeue(); have = true; }
                    }
                    if (!have) break;
                    try {
                        Pack pack;
                        if (!packs.TryGetValue(settings.Pack, out pack)) continue;
                        KeyDef def;
                        if (!pack.Keys.TryGetValue(item.Key, out def)) continue;
                        List<SoundClip> list = item.Value ? def.Press : def.Release;
                        if (list.Count == 0) continue;
                        SoundClip clip = list[rnd.Next(list.Count)];
                        Playback.Play(clip, settings.Volume);
                    } catch { }
                }
            }
        }

        void BuildMenu() {
            ContextMenuStrip menu = new ContextMenuStrip();

            miEnabled = new ToolStripMenuItem("Enabled (awaz on/off)");
            miEnabled.Checked = settings.Enabled;
            miEnabled.CheckOnClick = true;
            miEnabled.Click += new EventHandler(delegate(object s, EventArgs e) {
                settings.Enabled = miEnabled.Checked;
                settings.Save();
            });
            menu.Items.Add(miEnabled);

            menu.Items.Add(new ToolStripSeparator());

            // ---- Sound pack submenu ----
            ToolStripMenuItem miPacks = new ToolStripMenuItem("Sound pack");
            List<string> names = new List<string>(packs.Keys);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string pn in names) {
                string captured = pn;
                ToolStripMenuItem mi = new ToolStripMenuItem(pn);
                mi.Checked = (pn == settings.Pack);
                mi.Click += new EventHandler(delegate(object s, EventArgs e) {
                    settings.Pack = captured;
                    settings.Save();
                    foreach (ToolStripMenuItem other in miPacks.DropDownItems) {
                        if (other is ToolStripMenuItem) other.Checked = false;
                    }
                    mi.Checked = true;
                });
                miPacks.DropDownItems.Add(mi);
            }
            menu.Items.Add(miPacks);

            menu.Items.Add(new ToolStripSeparator());

            // ---- Volume ----
            miVolLabel = new ToolStripMenuItem("Volume: " + (int)Math.Round(settings.Volume * 100) + "%");
            miVolLabel.Enabled = false;
            menu.Items.Add(miVolLabel);

            volSlider = new TrackBar();
            volSlider.Minimum = 0;
            volSlider.Maximum = 100;
            volSlider.TickFrequency = 10;
            volSlider.Width = 150;
            volSlider.Value = (int)Math.Round(Math.Min(100, Math.Max(0, settings.Volume * 100)));
            volSlider.ValueChanged += new EventHandler(delegate(object s, EventArgs e) {
                settings.Volume = volSlider.Value / 100.0;
                miVolLabel.Text = "Volume: " + volSlider.Value + "%";
                settings.Save();
            });
            ToolStripControlHost host = new ToolStripControlHost(volSlider);
            host.AutoSize = false;
            menu.Items.Add(host);

            menu.Items.Add(new ToolStripSeparator());

            // ---- Start with Windows ----
            ToolStripMenuItem miAuto = new ToolStripMenuItem("Start with Windows (login par)");
            miAuto.Checked = settings.AutoStart;
            miAuto.CheckOnClick = true;
            miAuto.Click += new EventHandler(delegate(object s, EventArgs e) {
                settings.AutoStart = miAuto.Checked;
                Settings.SetAutoStart(miAuto.Checked);
                settings.Save();
            });
            menu.Items.Add(miAuto);

            // ---- Close old KeyClick ----
            ToolStripMenuItem miKillOld = new ToolStripMenuItem("Purana KeyClick band karein");
            miKillOld.Click += new EventHandler(delegate(object s, EventArgs e) {
                int killed = 0;
                foreach (Process p in Process.GetProcessesByName("keyclick")) {
                    try { p.Kill(); killed++; } catch { }
                }
                if (killed > 0) {
                    icon.ShowBalloonTip(1500, "KeyClick Pro", "Purana KeyClick band kar diya.", ToolTipIcon.Info);
                } else {
                    icon.ShowBalloonTip(1500, "KeyClick Pro", "Purana KeyClick chal nahi raha tha.", ToolTipIcon.Info);
                }
            });
            menu.Items.Add(miKillOld);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem miExit = new ToolStripMenuItem("Exit");
            miExit.Click += new EventHandler(delegate(object s, EventArgs e) { ExitApp(); });
            menu.Items.Add(miExit);

            icon = new NotifyIcon();
            try {
                icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            } catch {
                icon.Icon = SystemIcons.Application;
            }
            icon.Text = "KeyClick Pro";
            icon.ContextMenuStrip = menu;
            icon.Visible = true;
            icon.DoubleClick += new EventHandler(delegate(object s, EventArgs e) {
                miEnabled.Checked = !miEnabled.Checked;
                settings.Enabled = miEnabled.Checked;
                settings.Save();
            });
        }

        void ExitApp() {
            try {
                running = false;
                evt.Set();
                hook.Uninstall();
                if (worker != null && worker.IsAlive) worker.Join(600);
                icon.Visible = false;
                icon.Dispose();
            } catch { }
            Application.ExitThread();
        }
    }
}
