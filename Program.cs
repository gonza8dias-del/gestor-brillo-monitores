using System;
using System.Collections.Generic;
using System.Drawing;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GestorBrillo
{
    public class MonitorExterno
    {
        public IntPtr Handle { get; set; }
        public string Nombre { get; set; } = "Monitor Externo";
        public uint Min { get; set; } = 0;
        public uint Max { get; set; } = 100;
        public uint Actual { get; set; } = 50;
    }

    public class MainForm : Form
    {
        // --- APIs de Windows para brillo DDC/CI (Monitores externos) ---
        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);
        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref Rect lprcMonitor, IntPtr dwData);

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
        }

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint pdwMinimumBrightness, out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool DestroyPhysicalMonitors(uint dwPhysicalMonitorArraySize, PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        // --- Controles de la interfaz ---
        private FlowLayoutPanel panelControles = new();
        private CheckBox chkTopMost = new();
        private ComboBox comboMonitores = new();
        private List<Action<int>> aplicarATodos = new();
        private Action<int>? setBrilloNotebook;
        private List<MonitorExterno> monitoresExternos = new();
        private List<TrackBar> slidersNotebook = new();
        private List<TrackBar> slidersExternos = new();
        private List<Label> labelsNotebook = new();
        private List<Label> labelsExternos = new();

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
                Text = "☀️ Brillo y Escenas de Pantalla",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 46,
                TextAlign = ContentAlignment.MiddleCenter
            };

            // Barra superior: Selector de pantalla + Siempre visible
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

            // Panel de Escenas Rápidas
            var panelEscenas = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 56,
                Padding = new Padding(12, 6, 12, 4),
                FlowDirection = FlowDirection.LeftToRight
            };

            panelEscenas.Controls.Add(CrearBotonEscena("💼 Trabajo", Color.FromArgb(42, 105, 175), () => AplicarEscena(85, 80)));
            panelEscenas.Controls.Add(CrearBotonEscena("🌙 Noche", Color.FromArgb(72, 61, 139), () => AplicarEscena(25, 20)));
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
            setBrilloNotebook?.Invoke(brilloNotebook);
            for (int i = 0; i < slidersNotebook.Count; i++)
            {
                slidersNotebook[i].Value = Math.Clamp(brilloNotebook, 0, 100);
                labelsNotebook[i].Text = $"{brilloNotebook}%";
            }

            foreach (var ext in monitoresExternos)
            {
                uint val = (uint)(ext.Min + (ext.Max - ext.Min) * (brilloExterno / 100.0));
                SetMonitorBrightness(ext.Handle, val);
            }
            for (int i = 0; i < slidersExternos.Count; i++)
            {
                slidersExternos[i].Value = Math.Clamp(brilloExterno, 0, 100);
                labelsExternos[i].Text = $"{brilloExterno}%";
            }
        }

        private void DetectarYCargar()
        {
            panelControles.Controls.Clear();
            monitoresExternos.Clear();
            slidersNotebook.Clear();
            slidersExternos.Clear();
            labelsNotebook.Clear();
            labelsExternos.Clear();
            setBrilloNotebook = null;

            // 1. Pantalla interna de la Notebook (WMI)
            int? brilloNb = ObtenerBrilloNotebook();
            if (brilloNb.HasValue)
            {
                setBrilloNotebook = EstablecerBrilloNotebook;
                AgregarTarjeta(
                    "💻 Pantalla Notebook (Integrada)",
                    brilloNb.Value,
                    v => EstablecerBrilloNotebook(v),
                    Color.FromArgb(32, 54, 82),
                    true
                );
            }

            // 2. Monitores externos (DDC/CI)
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr hdc, ref Rect rect, IntPtr data) =>
            {
                if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out uint count) && count > 0)
                {
                    var array = new PHYSICAL_MONITOR[count];
                    if (GetPhysicalMonitorsFromHMONITOR(hMonitor, count, array))
                    {
                        foreach (var pm in array)
                        {
                            if (GetMonitorBrightness(pm.hPhysicalMonitor, out uint min, out uint cur, out uint max))
                            {
                                var ext = new MonitorExterno
                                {
                                    Handle = pm.hPhysicalMonitor,
                                    Nombre = string.IsNullOrWhiteSpace(pm.szPhysicalMonitorDescription)
                                        ? $"Monitor Externo {monitoresExternos.Count + 1}"
                                        : pm.szPhysicalMonitorDescription,
                                    Min = min,
                                    Max = max,
                                    Actual = cur
                                };
                                monitoresExternos.Add(ext);

                                int pct = (max > min) ? (int)((cur - min) * 100 / (max - min)) : 50;
                                AgregarTarjeta(
                                    $"🖥️ {ext.Nombre}",
                                    pct,
                                    v =>
                                    {
                                        uint raw = (uint)(ext.Min + (ext.Max - ext.Min) * (v / 100.0));
                                        SetMonitorBrightness(ext.Handle, raw);
                                    },
                                    Color.FromArgb(44, 44, 48),
                                    false
                                );
                            }
                        }
                    }
                }
                return true;
            }, IntPtr.Zero);

            if (panelControles.Controls.Count == 0)
            {
                panelControles.Controls.Add(new Label
                {
                    Text = "No se detectaron monitores compatibles con control de brillo por software.\n(Asegurate de activar DDC/CI en el menú de tu monitor externo).",
                    ForeColor = Color.LightGray,
                    Width = 380,
                    Height = 80,
                    Padding = new Padding(8)
                });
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
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Left = 12,
                Top = 10,
                Width = 305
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
                Minimum = 0,
                Maximum = 100,
                Value = Math.Clamp(valorInicial, 0, 100),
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
                byte b = (byte)Math.Clamp(nivel, 0, 100);
                using var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods");
                foreach (ManagementObject obj in searcher.Get())
                    obj.InvokeMethod("WmiSetBrightness", new object[] { uint.MaxValue, b });
            }
            catch { }
        }

        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }
}
