using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace SmartBrightness
{
    public partial class SliderForm : Form
    {

        public Action<int> OnOpacityChanged;

        public SliderForm()
        {
            InitializeComponent();
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            lblOpacity.Text = guna2TrackBar1.Value+"%";
            guna2TrackBar1.ValueChanged += guna2TrackBar1_ValueChanged;

            this.Deactivate += (s, e) => this.Hide();
        }

        private void guna2TrackBar1_ValueChanged(object sender, EventArgs e)
        {
            OnOpacityChanged?.Invoke(guna2TrackBar1.Value);
            lblOpacity.Text = guna2TrackBar1.Value + "%";
        }

        public void SetValue(int value)
        {
            guna2TrackBar1.Value = value;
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
    }


}
