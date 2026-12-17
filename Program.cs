using System;
using System.Collections.Generic;
using System.Drawing;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GestorBrillo
{
    // Ventana transparente que oscurece cualquier monitor (funciona en monitores antiguos)
    public class OverlayForm : Form
    {
        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        public OverlayForm(Screen pantalla)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.Black;
            Opacity = 0.0;
            StartPosition = FormStartPosition.Manual;
            Bounds = pantalla.Bounds;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // Permite que los clics atraviesen la capa oscura sin bloquear el mouse
            int style = GetWindowLong(Handle, -20);
            SetWindowLong(Handle, -20, style | 0x80000 | 0x20);
        }

        public void AjustarBrillo(int porcentaje)
        {
            // 100% = sin oscurecer (0.0), 10% = muy oscuro (0.85 máximo para no quedar en negro total)
            double opacidad = (100 - Math.Clamp(porcentaje, 10, 100)) * 0.0085;
            Opacity = opacidad;
            if (opacidad > 0.01 && !Visible) Show();
            else if (opacidad <= 0.01 && Visible) Hide();
        }
    }

    public class MainForm : Form
    {
        private FlowLayoutPanel panelControles = new();
        private CheckBox chkTopMost = new();
        private ComboBox comboMonitores = new();
        private List<OverlayForm> overlays = new();
        private List<TrackBar> slidersNotebook = new();
        private List<TrackBar> slidersExternos = new();
        private List<Label> labelsNotebook = new();
        private List<Label> labelsExternos = new();
        private bool tieneNotebook = false;

        public MainForm()
        {
            Text = "Gestor de Brillo y Escenas";
            Size = new Size(440, 560);
            MinimumSize = new Size(380, 440);
            BackColor = Color.FromArgb(24, 24, 28);
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            var lblTitulo = new Label
            {
                Text = "☀️ Brillo y Escenas (Universal)",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 46,
                TextAlign = ContentAlignment.MiddleCenter
            };

            var barraSuperior = new Panel { Dock = DockStyle.Top, Height = 40 };
            comboMonitores.DropDownStyle = ComboBoxStyle.DropDownList;
            comboMonitores.Width = 230;
            comboMonitores.Left = 14;
            comboMonitores.Top = 6;
            comboMonitores.SelectedIndexChanged += (s, e) => MoverAMonitor();

            chkTopMost.Text = "Siempre visible";
            chkTopMost.AutoSize = true;
            chkTopMost.Left = 260;
            chkTopMost.Top = 9;
            chkTopMost.CheckedChanged += (s, e) => TopMost = chkTopMost.Checked;

            barraSuperior.Controls.Add(comboMonitores);
            barraSuperior.Controls.Add(chkTopMost);

            var panelEscenas = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 56,
                Padding = new Padding(12, 6, 12, 4),
                FlowDirection = FlowDirection.LeftToRight
            };

            panelEscenas.Controls.Add(CrearBotonEscena("💼 Trabajo", Color.FromArgb(42, 105, 175), () => AplicarEscena(85, 85)));
            panelEscenas.Controls.Add(CrearBotonEscena("🌙 Noche", Color.FromArgb(72, 61, 139), () => AplicarEscena(25, 30)));
            panelEscenas.Controls.Add(CrearBotonEscena("🎮 Juego", Color.FromArgb(46, 139, 87), () => AplicarEscena(40, 100)));
            panelEscenas.Controls.Add(CrearBotonEscena("↻ Detectar", Color.FromArgb(62, 62, 68), () => DetectarYCargar()));

            panelControles.Dock = DockStyle.Fill;
            panelControles.AutoScroll = true;
            panelControles.FlowDirection = FlowDirection.TopDown;
            panelControles.WrapContents = false;
            panelControles.Padding = new Padding(12, 8, 12, 12);

            Controls.Add(panelControles);
            Controls.Add(panelEscenas);
            Controls.Add(barraSuperior);
            Controls.Add(lblTitulo);

            CargarListaPantallas();
            DetectarYCargar();
        }

        private Button CrearBotonEscena(string texto, Color color, Action onClick)
        {
            var btn = new Button
            {
                Text = texto,
                Width = 94,
                Height = 36,
                BackColor = color,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 0, 8, 0),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private void CargarListaPantallas()
        {
            comboMonitores.Items.Clear();
            var screens = Screen.AllScreens;
            int idxPrincipal = 0;
            for (int i = 0; i < screens.Length; i++)
            {
                var sc = screens[i];
                string texto = $"Pantalla {i + 1} ({sc.Bounds.Width}x{sc.Bounds.Height})";
                if (sc.Primary) { texto += " [Principal]"; idxPrincipal = i; }
                comboMonitores.Items.Add(texto);
            }
            if (comboMonitores.Items.Count > 0)
                comboMonitores.SelectedIndex = idxPrincipal;
        }

        private void MoverAMonitor()
        {
            int idx = comboMonitores.SelectedIndex;
            if (idx >= 0 && idx < Screen.AllScreens.Length)
            {
                var area = Screen.AllScreens[idx].WorkingArea;
                Location = new Point(area.Right - Width - 20, area.Top + 30);
            }
        }

        private void AplicarEscena(int brilloNotebook, int brilloExterno)
        {
            if (tieneNotebook)
            {
                EstablecerBrilloNotebook(brilloNotebook);
                for (int i = 0; i < slidersNotebook.Count; i++)
                {
                    slidersNotebook[i].Value = Math.Clamp(brilloNotebook, 10, 100);
                    labelsNotebook[i].Text = $"{brilloNotebook}%";
                }
            }

            foreach (var ov in overlays)
                ov.AjustarBrillo(brilloExterno);

            for (int i = 0; i < slidersExternos.Count; i++)
            {
                slidersExternos[i].Value = Math.Clamp(brilloExterno, 10, 100);
                labelsExternos[i].Text = $"{brilloExterno}%";
            }
        }

        private void DetectarYCargar()
        {
            // Limpiar capas oscuras anteriores
            foreach (var ov in overlays) ov.Close();
            overlays.Clear();
            panelControles.Controls.Clear();
            slidersNotebook.Clear();
            slidersExternos.Clear();
            labelsNotebook.Clear();
            labelsExternos.Clear();

            // 1. Pantalla interna de la Notebook (hardware)
            int? brilloNb = ObtenerBrilloNotebook();
            tieneNotebook = brilloNb.HasValue;
            if (brilloNb.HasValue)
            {
                AgregarTarjeta(
                    "💻 Pantalla Notebook (Hardware)",
                    brilloNb.Value,
                    v => EstablecerBrilloNotebook(v),
                    Color.FromArgb(32, 54, 82),
                    true
                );
            }

            // 2. Todas las pantallas conectadas (Software / Capa oscura universal)
            var screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                var sc = screens[i];
                // Si ya tenemos control por hardware para la principal de la notebook, la saltamos o agregamos solo las secundarias
                if (tieneNotebook && sc.Primary && screens.Length > 1) continue;

                var overlay = new OverlayForm(sc);
                overlays.Add(overlay);

                string etiqueta = $"🖥️ Pantalla {i + 1} ({sc.Bounds.Width}x{sc.Bounds.Height}) - Software";
                AgregarTarjeta(
                    etiqueta,
                    100,
                    v => overlay.AjustarBrillo(v),
                    Color.FromArgb(44, 44, 48),
                    false
                );
            }
        }

        private void AgregarTarjeta(string titulo, int valorInicial, Action<int> onCambio, Color colorFondo, bool esNotebook)
        {
            var card = new Panel
            {
                Width = 390,
                Height = 88,
                BackColor = colorFondo,
                Margin = new Padding(0, 0, 0, 10)
            };

            var lblNombre = new Label
            {
                Text = titulo,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Left = 12,
                Top = 10,
                Width = 310
            };

            var lblPct = new Label
            {
                Text = $"{valorInicial}%",
                Left = 325,
                Top = 10,
                Width = 52,
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };

            var slider = new TrackBar
            {
                Minimum = 10,
                Maximum = 100,
                Value = Math.Clamp(valorInicial, 10, 100),
                TickStyle = TickStyle.None,
                Left = 8,
                Top = 38,
                Width = 372
            };

            slider.Scroll += (s, e) =>
            {
                lblPct.Text = $"{slider.Value}%";
                onCambio(slider.Value);
            };

            card.Controls.Add(lblNombre);
            card.Controls.Add(lblPct);
            card.Controls.Add(slider);
            panelControles.Controls.Add(card);

            if (esNotebook) { slidersNotebook.Add(slider); labelsNotebook.Add(lblPct); }
            else { slidersExternos.Add(slider); labelsExternos.Add(lblPct); }
        }

        private int? ObtenerBrilloNotebook()
        {
            try
            {
                using var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
                foreach (ManagementObject obj in searcher.Get())
                    return Convert.ToInt32(obj["CurrentBrightness"]);
            }
            catch { }
            return null;
        }

        private void EstablecerBrilloNotebook(int nivel)
        {
            try
            {
                byte b = (byte)Math.Clamp(nivel, 10, 100);
                using var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
                foreach (ManagementObject obj in searcher.Get())
                    obj.InvokeMethod("WmiSetBrightness", new object[] { uint.MaxValue, b });
            }
            catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            foreach (var ov in overlays) ov.Close();
            base.OnFormClosed(e);
        }

        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }
}
