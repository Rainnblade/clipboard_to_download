// Clipboard to Download
// A Windows tray app that saves the image on the clipboard to the Downloads folder,
// either by clicking the tray icon or by pressing a user-chosen global hotkey.
//
// Written for the C# 5 compiler that ships with Windows (.NET Framework 4.x),
// so it avoids newer syntax such as string interpolation and "?.".

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ClipboardToDownload
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "ClipboardToDownload_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("Clipboard to Download is already running (look for it in the system tray).",
                        "Clipboard to Download", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp());
            }
        }
    }

    // A hotkey is a set of modifier keys plus one ordinary key.
    struct Hotkey
    {
        public Keys Modifiers; // Combination of Keys.Control, Keys.Alt, Keys.Shift
        public bool Win;
        public Keys Key;

        public bool IsSet { get { return Key != Keys.None; } }

        public override string ToString()
        {
            if (!IsSet) return "(none)";
            string s = "";
            if ((Modifiers & Keys.Control) != 0) s += "Ctrl+";
            if ((Modifiers & Keys.Alt) != 0) s += "Alt+";
            if ((Modifiers & Keys.Shift) != 0) s += "Shift+";
            if (Win) s += "Win+";
            return s + KeyName(Key);
        }

        static string KeyName(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
            return k.ToString();
        }

        public string Serialize()
        {
            return ((int)Modifiers) + "," + (Win ? "1" : "0") + "," + ((int)Key);
        }

        public static Hotkey Parse(string s)
        {
            Hotkey h = new Hotkey();
            try
            {
                string[] parts = s.Split(',');
                h.Modifiers = (Keys)int.Parse(parts[0]);
                h.Win = parts[1] == "1";
                h.Key = (Keys)int.Parse(parts[2]);
            }
            catch
            {
                h = new Hotkey();
            }
            return h;
        }
    }

    static class Settings
    {
        static string Dir
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "ClipboardToDownload");
            }
        }

        static string FilePath { get { return Path.Combine(Dir, "hotkey.txt"); } }

        // True until the user has either chosen a hotkey or skipped choosing one.
        public static bool IsFirstRun { get { return !File.Exists(FilePath); } }

        public static Hotkey LoadHotkey()
        {
            try
            {
                if (File.Exists(FilePath)) return Hotkey.Parse(File.ReadAllText(FilePath).Trim());
            }
            catch { }
            return new Hotkey();
        }

        static string OptionsPath { get { return Path.Combine(Dir, "save-text.txt"); } }

        // Whether text on the clipboard is saved as a .txt file. On unless turned off.
        public static bool LoadSaveText()
        {
            try
            {
                if (File.Exists(OptionsPath)) return File.ReadAllText(OptionsPath).Trim() != "0";
            }
            catch { }
            return true;
        }

        public static void SaveSaveText(bool on)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(OptionsPath, on ? "1" : "0");
        }

        public static void SaveHotkey(Hotkey h)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, h.Serialize());
        }
    }

    static class NativeMethods
    {
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8, MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint dwFlags,
            IntPtr hToken, out IntPtr ppszPath);

        static readonly Guid FOLDERID_Downloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");

        // The real Downloads folder, even if the user has moved it.
        public static string GetDownloadsFolder()
        {
            IntPtr p;
            if (SHGetKnownFolderPath(FOLDERID_Downloads, 0, IntPtr.Zero, out p) == 0)
            {
                try { return Marshal.PtrToStringUni(p); }
                finally { Marshal.FreeCoTaskMem(p); }
            }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }
    }

    // Invisible window that receives WM_HOTKEY messages.
    class HotkeyWindow : NativeWindow, IDisposable
    {
        const int HotkeyId = 1;
        bool registered;
        public event EventHandler Pressed;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams());
        }

        public bool Register(Hotkey h)
        {
            Unregister();
            if (!h.IsSet) return true;
            uint mods = NativeMethods.MOD_NOREPEAT;
            if ((h.Modifiers & Keys.Control) != 0) mods |= NativeMethods.MOD_CONTROL;
            if ((h.Modifiers & Keys.Alt) != 0) mods |= NativeMethods.MOD_ALT;
            if ((h.Modifiers & Keys.Shift) != 0) mods |= NativeMethods.MOD_SHIFT;
            if (h.Win) mods |= NativeMethods.MOD_WIN;
            registered = NativeMethods.RegisterHotKey(Handle, HotkeyId, mods, (uint)h.Key);
            return registered;
        }

        public void Unregister()
        {
            if (registered)
            {
                NativeMethods.UnregisterHotKey(Handle, HotkeyId);
                registered = false;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                if (Pressed != null) Pressed(this, EventArgs.Empty);
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            Unregister();
            DestroyHandle();
        }
    }

    // Dialog where the user presses the key combination they want.
    class HotkeyDialog : Form
    {
        readonly TextBox box;
        readonly Button ok;
        public Hotkey Result { get; private set; }
        bool winDown;

        public const string WelcomeText =
            "Clipboard to Download saves what's on your clipboard straight to your " +
            "Downloads folder, so you can attach it anywhere that asks for a file.\n\n" +
            "How to use it:\n" +
            "  1.  Copy an image (a screenshot, a picture from a web page, an image file) or some text.\n" +
            "  2.  Left-click the blue arrow icon in the system tray, or press your hotkey.\n" +
            "  3.  Images are saved as PNG files, text as .txt files. Click the pop-up to see the file.\n\n" +
            "If the clipboard has both an image and text, the image is saved. " +
            "Right-click the tray icon to change the hotkey, turn text saving off, open Downloads, or exit. " +
            "If you can't see the icon, click the ^ arrow near the clock.";

        public HotkeyDialog(Hotkey current, bool firstRun)
        {
            Result = current;
            Text = firstRun ? "Welcome to Clipboard to Download" : "Set hotkey";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            TopMost = true;
            KeyPreview = true;

            int width = firstRun ? 460 : 360;
            int top = 10;

            if (firstRun)
            {
                Label welcome = new Label();
                welcome.Text = WelcomeText;
                Size need = TextRenderer.MeasureText(WelcomeText, Font, new Size(width - 24, 0),
                    TextFormatFlags.WordBreak);
                welcome.SetBounds(12, top, width - 24, need.Height + 6);
                Controls.Add(welcome);
                top += need.Height + 12;

                Label heading = new Label();
                heading.Text = "Choose a hotkey (optional)";
                heading.Font = new Font(Font, FontStyle.Bold);
                heading.SetBounds(12, top, width - 24, 18);
                Controls.Add(heading);
                top += 22;
            }

            Label label = new Label();
            label.Text = "Click the box, then press the key combination you want.\n" +
                         "Use at least one of Ctrl, Alt, Shift or Win.";
            label.SetBounds(12, top, width - 24, 34);
            Controls.Add(label);
            top += 40;

            box = new TextBox();
            box.ReadOnly = true;
            box.BackColor = SystemColors.Window;
            box.TextAlign = HorizontalAlignment.Center;
            box.Font = new Font(Font.FontFamily, 11f);
            box.SetBounds(12, top, width - 24, 28);
            top += 42;
            box.Text = current.ToString();
            box.KeyDown += OnBoxKeyDown;
            box.KeyUp += OnBoxKeyUp;
            Controls.Add(box);

            ok = new Button();
            ok.Text = "OK";
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(width - 168, top, 75, 26);
            ok.Enabled = current.IsSet;
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = firstRun ? "Skip" : "Cancel";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(width - 87, top, 75, 26);
            Controls.Add(cancel);

            ClientSize = new Size(width, top + 38);
            CancelButton = cancel;
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            // Let Tab, Enter, Escape etc. be captured as hotkey keys while the box has focus.
            if (box.Focused && (keyData & Keys.KeyCode) != Keys.Escape) return false;
            return base.ProcessDialogKey(keyData);
        }

        void OnBoxKeyDown(object sender, KeyEventArgs e)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;

            if (e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin) { winDown = true; return; }
            if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu)
            {
                return; // waiting for the actual key
            }

            Hotkey h = new Hotkey();
            h.Modifiers = e.Modifiers;
            h.Win = winDown;
            h.Key = e.KeyCode;

            if (h.Modifiers == Keys.None && !h.Win)
            {
                box.Text = "Add Ctrl, Alt, Shift or Win";
                ok.Enabled = false;
                return;
            }
            Result = h;
            box.Text = h.ToString();
            ok.Enabled = true;
        }

        void OnBoxKeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin) winDown = false;
        }
    }

    // A small pop-up in the bottom-right corner that fades away by itself.
    // It never takes focus, so it doesn't interrupt typing.
    class ToastForm : Form
    {
        const int WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8, WS_EX_NOACTIVATE = 0x08000000;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly Action onClick;
        int ticks;

        public ToastForm(string title, string text, ToolTipIcon icon, Action onClick)
        {
            this.onClick = onClick;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(32, 32, 32);
            ForeColor = Color.White;
            Width = 330;
            Cursor = onClick != null ? Cursors.Hand : Cursors.Default;

            Color accent = icon == ToolTipIcon.Error ? Color.FromArgb(232, 72, 72)
                : icon == ToolTipIcon.Warning ? Color.FromArgb(240, 170, 40)
                : Color.FromArgb(60, 190, 100);

            Panel bar = new Panel();
            bar.BackColor = accent;
            bar.Dock = DockStyle.Left;
            bar.Width = 6;
            Controls.Add(bar);

            Label t = new Label();
            t.Text = title;
            t.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            t.ForeColor = Color.White;
            t.AutoSize = false;
            t.SetBounds(18, 10, Width - 30, 24);
            Controls.Add(t);

            Label body = new Label();
            body.Text = text;
            body.Font = new Font("Segoe UI", 9.5f);
            body.ForeColor = Color.FromArgb(210, 210, 210);
            body.AutoSize = false;
            Size need = TextRenderer.MeasureText(text, body.Font, new Size(Width - 30, 0), TextFormatFlags.WordBreak);
            body.SetBounds(18, 36, Width - 30, need.Height + 4);
            Controls.Add(body);

            Height = body.Bottom + 12;

            foreach (Control c in Controls) c.Click += OnClicked;
            Click += OnClicked;

            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right - Width - 16, area.Bottom - Height - 16);

            timer.Interval = 50;
            timer.Tick += OnTick;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public void ShowToast()
        {
            Opacity = 0.97;
            Show();
            timer.Start();
        }

        void OnTick(object sender, EventArgs e)
        {
            ticks++;
            if (ticks > 60) // ~3 seconds visible, then fade out
            {
                Opacity -= 0.1;
                if (Opacity <= 0.05) Close();
            }
        }

        void OnClicked(object sender, EventArgs e)
        {
            Close();
            if (onClick != null) onClick();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }

    class TrayApp : ApplicationContext
    {
        readonly NotifyIcon tray;
        readonly HotkeyWindow hotkeyWindow;
        readonly ToolStripMenuItem hotkeyItem;
        readonly ToolStripMenuItem saveTextItem;
        Hotkey hotkey;
        bool saveText;
        string lastSavedPath;
        string lastSavedHash;
        ToastForm toast;

        public TrayApp()
        {
            hotkeyWindow = new HotkeyWindow();
            hotkeyWindow.Pressed += delegate { SaveClipboard(); };
            saveText = Settings.LoadSaveText();

            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem saveItem = new ToolStripMenuItem("Save clipboard to Downloads", null,
                delegate { SaveClipboard(); });
            saveItem.Font = new Font(saveItem.Font, FontStyle.Bold);
            menu.Items.Add(saveItem);
            hotkeyItem = new ToolStripMenuItem("Set hotkey...", null, delegate { ChooseHotkey(false); });
            menu.Items.Add(hotkeyItem);
            saveTextItem = new ToolStripMenuItem("Save text too");
            saveTextItem.CheckOnClick = true;
            saveTextItem.Checked = saveText;
            saveTextItem.CheckedChanged += delegate
            {
                saveText = saveTextItem.Checked;
                Settings.SaveSaveText(saveText);
                Notify(saveText ? "Text saving on" : "Text saving off",
                    saveText ? "Copied text will be saved as a .txt file." : "Only images will be saved.",
                    ToolTipIcon.Info);
            };
            menu.Items.Add(saveTextItem);
            menu.Items.Add("Open Downloads folder", null, delegate { OpenDownloads(); });
            menu.Items.Add("Help", null, delegate { ShowHelp(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { ExitThread(); });

            tray = new NotifyIcon();
            tray.Icon = MakeIcon();
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) SaveClipboard();
            };

            hotkey = Settings.LoadHotkey();
            if (hotkey.IsSet && !hotkeyWindow.Register(hotkey))
            {
                Notify("Hotkey unavailable",
                    hotkey + " is already used by another program. Right-click the tray icon to pick another.",
                    ToolTipIcon.Warning);
            }
            UpdateLabels();

            if (Settings.IsFirstRun)
            {
                ChooseHotkey(true);
            }
        }

        void UpdateLabels()
        {
            string hk = hotkey.IsSet ? hotkey.ToString() : "no hotkey set";
            hotkeyItem.Text = "Set hotkey... (" + hk + ")";
            string tip = "Clipboard to Download - click to save (" + hk + ")";
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip; // NotifyIcon limit
        }

        void ChooseHotkey(bool firstRun)
        {
            hotkeyWindow.Unregister(); // so the current combo can be pressed in the dialog
            using (HotkeyDialog dlg = new HotkeyDialog(hotkey, firstRun))
            {
                if (dlg.ShowDialog() == DialogResult.OK && dlg.Result.IsSet)
                {
                    if (hotkeyWindow.Register(dlg.Result))
                    {
                        hotkey = dlg.Result;
                        Settings.SaveHotkey(hotkey);
                        Notify("Hotkey set", "Press " + hotkey + " to save the clipboard image.", ToolTipIcon.Info);
                    }
                    else
                    {
                        MessageBox.Show(dlg.Result + " is already used by another program. Please choose another.",
                            "Clipboard to Download", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        hotkeyWindow.Register(hotkey);
                        ChooseHotkey(firstRun);
                        return;
                    }
                }
                else
                {
                    hotkeyWindow.Register(hotkey);
                    if (firstRun)
                    {
                        Settings.SaveHotkey(hotkey); // remember the skip so we don't ask again
                        Notify("Clipboard to Download is running",
                            "Left-click the tray icon to save the clipboard image. " +
                            "Right-click it to set a hotkey later.", ToolTipIcon.Info);
                    }
                }
            }
            UpdateLabels();
        }

        void SaveClipboard()
        {
            try
            {
                byte[] bytes;
                string ext;
                bool isText;
                if (!ReadClipboard(saveText, out bytes, out ext, out isText))
                {
                    if (saveText)
                        Notify("Nothing to save", "Copy an image or some text first, then try again.",
                            ToolTipIcon.Warning);
                    else
                        Notify("No image on clipboard", "Copy an image first, then try again.\n" +
                            "(Text saving is off. Turn it on from the tray menu.)", ToolTipIcon.Warning);
                    return;
                }
                string what = isText ? "text" : "image";

                // Don't save the same image twice in a row (e.g. an accidental double click).
                string hash = Hash(bytes);
                if (hash == lastSavedHash && lastSavedPath != null && File.Exists(lastSavedPath))
                {
                    Notify("Already saved", "This " + what + " is already in Downloads as\n" +
                        Path.GetFileName(lastSavedPath) + "\nCopy something new to save another.",
                        ToolTipIcon.Warning, ShowLastSaved);
                    return;
                }

                string folder = NativeMethods.GetDownloadsFolder();
                Directory.CreateDirectory(folder);
                string path = UniquePath(folder, "clipboard_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"), ext);
                File.WriteAllBytes(path, bytes);

                lastSavedPath = path;
                lastSavedHash = hash;
                Notify((isText ? "Text" : "Image") + " saved to Downloads",
                    Path.GetFileName(path) + "\nClick here to show it.",
                    ToolTipIcon.Info, ShowLastSaved);
            }
            catch (Exception ex)
            {
                Notify("Could not save image", ex.Message, ToolTipIcon.Error);
            }
        }

        // Reads the clipboard image into memory. Prefers the raw PNG data (keeps transparency),
        // then the bitmap, then an image file copied in File Explorer.
        static bool ReadClipboard(bool allowText, out byte[] bytes, out string ext, out bool isText)
        {
            bytes = null;
            ext = ".png";
            isText = false;
            IDataObject data = Clipboard.GetDataObject();
            if (data == null) return false;

            if (data.GetDataPresent("PNG"))
            {
                MemoryStream ms = data.GetData("PNG") as MemoryStream;
                if (ms != null && ms.Length > 0)
                {
                    bytes = ms.ToArray();
                    return true;
                }
            }

            if (Clipboard.ContainsImage())
            {
                using (Image img = Clipboard.GetImage())
                {
                    if (img != null)
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            img.Save(ms, ImageFormat.Png);
                            bytes = ms.ToArray();
                            return true;
                        }
                    }
                }
            }

            if (Clipboard.ContainsFileDropList())
            {
                foreach (string file in Clipboard.GetFileDropList())
                {
                    string e = Path.GetExtension(file).ToLowerInvariant();
                    if (e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".gif" ||
                        e == ".bmp" || e == ".webp")
                    {
                        bytes = File.ReadAllBytes(file);
                        ext = e;
                        return true;
                    }
                }
            }

            // Plain text, saved as UTF-8 so emoji and accented letters survive.
            if (allowText && Clipboard.ContainsText(TextDataFormat.UnicodeText))
            {
                string text = Clipboard.GetText(TextDataFormat.UnicodeText);
                if (text.Trim().Length > 0)
                {
                    bytes = new System.Text.UTF8Encoding(false).GetBytes(text);
                    ext = ".txt";
                    isText = true;
                    return true;
                }
            }
            return false;
        }

        static string Hash(byte[] bytes)
        {
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(bytes));
        }

        static string UniquePath(string folder, string name, string ext)
        {
            string path = Path.Combine(folder, name + ext);
            int n = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(folder, name + "_" + n + ext);
                n++;
            }
            return path;
        }

        void Notify(string title, string text, ToolTipIcon icon)
        {
            Notify(title, text, icon, null);
        }

        // Shows our own pop-up instead of a Windows notification, which Focus Assist or
        // notification settings can silently hide.
        void Notify(string title, string text, ToolTipIcon icon, Action onClick)
        {
            if (toast != null && !toast.IsDisposed) toast.Close();
            toast = new ToastForm(title, text, icon, onClick);
            toast.ShowToast();
        }

        void ShowLastSaved()
        {
            if (lastSavedPath != null && File.Exists(lastSavedPath))
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + lastSavedPath + "\"");
        }

        void ShowHelp()
        {
            string hk = hotkey.IsSet
                ? "Your hotkey is " + hotkey + "."
                : "You haven't set a hotkey. Right-click the tray icon and choose \"Set hotkey...\" to add one.";
            MessageBox.Show(HotkeyDialog.WelcomeText + "\n\n" + hk +
                "\n\nText saving is " + (saveText ? "on" : "off") +
                " (right-click the tray icon \u2192 \"Save text too\" to change it)." +
                "\n\nSaving the same thing twice in a row is skipped, so an extra click won't make a copy.",
                "How to use Clipboard to Download", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        static void OpenDownloads()
        {
            System.Diagnostics.Process.Start("explorer.exe", "\"" + NativeMethods.GetDownloadsFolder() + "\"");
        }

        // Draws a simple "download arrow" icon so no .ico file is needed.
        static Icon MakeIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(30, 120, 220)))
                        g.FillEllipse(bg, 1, 1, 30, 30);
                    using (SolidBrush fg = new SolidBrush(Color.White))
                    {
                        g.FillRectangle(fg, 13, 6, 6, 11);
                        g.FillPolygon(fg, new Point[] { new Point(8, 16), new Point(24, 16), new Point(16, 24) });
                        g.FillRectangle(fg, 8, 25, 16, 3);
                    }
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        protected override void ExitThreadCore()
        {
            tray.Visible = false;
            tray.Dispose();
            hotkeyWindow.Dispose();
            base.ExitThreadCore();
        }
    }
}
