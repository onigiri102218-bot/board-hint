using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

static class HomeProbe {
    [STAThread]
    static int Main() {
        Application.EnableVisualStyles();
        var app = new Assistant(false);
        try {
            app.ShowHome();
            HomeWindow home = null;
            for (int i = 0; i < 40; i++) {
                Application.DoEvents();
                Thread.Sleep(50);
                foreach (Form f in Application.OpenForms) if (f is HomeWindow) home = (HomeWindow)f;
                if (home != null && home.Visible) break;
            }
            if (home == null) { Console.WriteLine("FAIL: no home window"); return 1; }
            string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "artifacts");
            Directory.CreateDirectory(dir);
            for (int page = 0; page < 5; page++) {
                home.ShowPage(page);
                for (int i = 0; i < 8; i++) { Application.DoEvents(); Thread.Sleep(30); }
                using (var bmp = new Bitmap(home.Width, home.Height)) {
                    home.DrawToBitmap(bmp, new Rectangle(0, 0, home.Width, home.Height));
                    bmp.Save(Path.Combine(dir, "home-" + page + ".png"), ImageFormat.Png);
                }
            }
            Console.WriteLine("home ok " + home.Width + "x" + home.Height);
            home.CloseForExit();
            home.Dispose();
            return 0;
        } catch (Exception ex) {
            Console.WriteLine("FAIL: " + ex);
            return 1;
        }
    }
}
