using System.Windows;
using OpcPlcConnector.Models;

namespace OpcPlcConnector.Views.Dialogs
{
    public partial class DeviceEditDialog : Window
    {
        private readonly Device _device;
        public DeviceEditDialog(Device device)
        {
            InitializeComponent();
            _device = device;
            txtName.Text = device.DeviceName;
            cmbType.Text = device.DeviceType;
            txtLoc.Text = device.Location;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            _device.DeviceName = txtName.Text;
            _device.DeviceType = cmbType.Text;
            _device.Location = txtLoc.Text;
            DialogResult = true;
        }
    }
}