using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SmartBrightness
{
    public partial class FirstScreenForm : Form
    {
        public int SelectedOpacity { get; private set; } = 50;

        public FirstScreenForm()
        {
            InitializeComponent();


        }

        private void btnOk_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
