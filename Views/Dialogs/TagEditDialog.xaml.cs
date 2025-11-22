using System.Windows;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.Views.Dialogs
{
    public partial class TagEditDialog : Window
    {
        private readonly TagConfiguration _tag;
        private readonly PlcCommunicationManager _plc;

        public TagEditDialog(TagConfiguration tag, int deviceId, PlcCommunicationManager plc)
        {
            InitializeComponent();
            _tag = tag;
            _plc = plc;

            // Init UI
            txtName.Text = tag.TagName;
            txtPath.Text = tag.TagPath;
            cmbType.Text = tag.DataType;
            txtMin.Text = tag.NormalMin.ToString();
            txtMax.Text = tag.NormalMax.ToString();
            chkMonitor.IsChecked = tag.IsMonitored;
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new BrowseDialog(_plc);
            if (dlg.ShowDialog() == true) txtPath.Text = dlg.SelectedPath;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            _tag.TagName = txtName.Text;
            _tag.TagPath = txtPath.Text;
            _tag.DataType = cmbType.Text;
            double.TryParse(txtMin.Text, out double min); _tag.NormalMin = min;
            double.TryParse(txtMax.Text, out double max); _tag.NormalMax = max;
            _tag.IsMonitored = chkMonitor.IsChecked == true;
            DialogResult = true;
        }
    }
}