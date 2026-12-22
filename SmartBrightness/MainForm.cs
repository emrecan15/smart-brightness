using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SmartBrightness
{
    public partial class MainForm : Form
    {
        private NotifyIcon trayIcon;
        private OverlayForm overlayForm;
        private SliderForm sliderForm;
        private int currentOpacity = 50;
        private ContextMenuStrip contextMenu;


        public MainForm()
        {
            InitializeComponent();

            InitializeTrayIcon();

            InitializeOverlay();

        }

        private void InitializeTrayIcon()
        {
            trayIcon = new NotifyIcon
            {
               
                Icon = Properties.Resources.SmartBrightnessBlack, 
                Text = "SmartBrightness - " + currentOpacity + "%",
                Visible = true
            };

            trayIcon.MouseClick += TrayIcon_MouseClick;

            
            contextMenu = new ContextMenuStrip();
            
            contextMenu.Items.Add("Settings", null, (s, e) =>
            {
                

            });

            contextMenu.Items.Add("Exit", null, (s, e) =>
            {

                trayIcon.Visible = false;

                Application.Exit();
            });
            trayIcon.ContextMenuStrip = contextMenu;
        }

        private void TrayIcon_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowSliderMenu();
 
            }

            
        }
        

        private void ShowSliderMenu()
        {
            if (sliderForm == null)
            {
                sliderForm = new SliderForm();
                sliderForm.OnOpacityChanged = (val) =>
                {
                    currentOpacity = val;
                    UpdateOverlayOpacity();
                };
            }

            
            var screen = Screen.PrimaryScreen.WorkingArea;
            int width = 330;   
            int height = 70;   

            int x = screen.Right - width;
            int y = screen.Bottom - height;

            sliderForm.Size = new Size(width, height);
            sliderForm.Location = new Point(x, y);



            sliderForm.SetValue(currentOpacity);
            sliderForm.Show();
            sliderForm.Activate();
        }

        private void InitializeOverlay()
        {
            
            if (overlayForm == null || overlayForm.IsDisposed)
            {
                
                overlayForm = new OverlayForm();
                
                overlayForm.SetOpacity(currentOpacity); 
               
                overlayForm.Show();
                
            }
            else
            {
                overlayForm.SetOpacity(currentOpacity);
            }

            
            trayIcon.Text = "SmartBrightness - " + currentOpacity + "%";
        }

        private void UpdateOverlayOpacity()
        {
            if (overlayForm != null && !overlayForm.IsDisposed)
            {
                overlayForm.SetOpacity(currentOpacity);
                trayIcon.Text = "SmartBrightness - " + currentOpacity + "%";
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW (Alt+Tab'ta gizler)
                return cp;
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            this.ShowInTaskbar = false; // Görev çubuğunda görünmez
            this.WindowState = FormWindowState.Minimized;
            this.Visible = false; 
        }



        private void MainForm_FormClosed(object sender, FormClosedEventArgs e)
        {
            trayIcon.Visible = false; 
            Application.Exit();
        }
    }
}
