using System.Collections.ObjectModel;
using OpcPlcConnector.Core;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    public class ConfigurationViewModel : ObservableObject
    {
        private readonly DatabaseManager _db;
        private readonly PlcCommunicationManager _plc;
        private readonly IDialogService _dialogService;

        public ObservableCollection<Device> Devices { get; } = new ObservableCollection<Device>();
        public ObservableCollection<TagConfiguration> Tags { get; } = new ObservableCollection<TagConfiguration>();

        private Device _selectedDevice;
        public Device SelectedDevice
        {
            get => _selectedDevice;
            set
            {
                if (SetProperty(ref _selectedDevice, value))
                {
                    LoadTags();
                    EditDeviceCommand.RaiseCanExecuteChanged();
                    DeleteDeviceCommand.RaiseCanExecuteChanged();
                    AddTagCommand.RaiseCanExecuteChanged();
                }
            }
        }

        private TagConfiguration _selectedTag;
        public TagConfiguration SelectedTag
        {
            get => _selectedTag;
            set
            {
                SetProperty(ref _selectedTag, value);
                EditTagCommand.RaiseCanExecuteChanged();
                DeleteTagCommand.RaiseCanExecuteChanged();
            }
        }

        public RelayCommand AddDeviceCommand { get; }
        public RelayCommand EditDeviceCommand { get; }
        public RelayCommand DeleteDeviceCommand { get; }
        public RelayCommand AddTagCommand { get; }
        public RelayCommand EditTagCommand { get; }
        public RelayCommand DeleteTagCommand { get; }

        public ConfigurationViewModel(DatabaseManager db, PlcCommunicationManager plc, IDialogService dialog)
        {
            _db = db; _plc = plc; _dialogService = dialog;

            AddDeviceCommand = new RelayCommand(AddDevice);
            EditDeviceCommand = new RelayCommand(EditDevice, _ => SelectedDevice != null);
            DeleteDeviceCommand = new RelayCommand(DeleteDevice, _ => SelectedDevice != null);
            AddTagCommand = new RelayCommand(AddTag, _ => SelectedDevice != null);
            EditTagCommand = new RelayCommand(EditTag, _ => SelectedTag != null);
            DeleteTagCommand = new RelayCommand(DeleteTag, _ => SelectedTag != null);

            LoadDevices();
        }

        private void LoadDevices()
        {
            Devices.Clear();
            foreach (var d in _db.GetAllDevices()) Devices.Add(d);
        }

        private void LoadTags()
        {
            Tags.Clear();
            if (SelectedDevice == null) return;
            foreach (var t in _db.GetTagsByDevice(SelectedDevice.DeviceId)) Tags.Add(t);
        }

        private void AddDevice(object obj)
        {
            var newDevice = new Device { InstallDate = System.DateTime.Now, Status = "Normal" };
            if (_dialogService.ShowDeviceEditDialog(newDevice))
            {
                _db.AddDevice(newDevice);
                LoadDevices();
            }
        }

        private void EditDevice(object obj)
        {
            if (_dialogService.ShowDeviceEditDialog(SelectedDevice))
            {
                _db.UpdateDevice(SelectedDevice);
                LoadDevices(); // 刷新 UI
            }
        }

        private void DeleteDevice(object obj)
        {
            if (_dialogService.ShowConfirm($"确定删除设备 '{SelectedDevice.DeviceName}' 吗?", "删除"))
            {
                _db.DeleteDevice(SelectedDevice.DeviceId);
                LoadDevices();
                Tags.Clear();
            }
        }

        private void AddTag(object obj)
        {
            var newTag = new TagConfiguration { DeviceId = SelectedDevice.DeviceId, IsMonitored = true, SamplingInterval = 1000 };
            if (_dialogService.ShowTagEditDialog(newTag, SelectedDevice.DeviceId, _plc))
            {
                _db.AddTagConfiguration(newTag);
                LoadTags();
            }
        }

        private void EditTag(object obj)
        {
            if (_dialogService.ShowTagEditDialog(SelectedTag, SelectedDevice.DeviceId, _plc))
            {
                _db.UpdateTagConfiguration(SelectedTag);
                LoadTags();
            }
        }

        private void DeleteTag(object obj)
        {
            if (_dialogService.ShowConfirm($"确定删除标签 '{SelectedTag.TagName}' 吗?", "删除"))
            {
                _db.DeleteTag(SelectedTag.TagId);
                LoadTags();
            }
        }
    }
}