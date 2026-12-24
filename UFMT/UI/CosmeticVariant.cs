using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace UFMT.UI
{
    public class CosmeticVariant : INotifyPropertyChanged
    {
        [JsonIgnore]
        public bool IsLoading { get; set; } = true;

        [JsonIgnore]
        public Action SaveRequested { get; set; }

        private string _name = string.Empty;
        public string Name
        {
            get => _name;
            set
            {
                string newValue = value ?? string.Empty;
                if (_name != newValue)
                {
                    _name = newValue;
                    OnPropertyChanged();
                }
            }
        }

        private string _smallIcon = string.Empty;
        public string SmallIcon
        {
            get => _smallIcon;
            set
            {
                string newValue = value ?? string.Empty;
                if (_smallIcon != newValue)
                {
                    _smallIcon = newValue;
                    OnPropertyChanged();
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SmallIconDisplay)));
                }
            }
        }

        private string _largeIcon = string.Empty;
        public string LargeIcon
        {
            get => _largeIcon;
            set
            {
                string newValue = value ?? string.Empty;
                if (_largeIcon != newValue)
                {
                    _largeIcon = newValue;
                    OnPropertyChanged();
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LargeIconDisplay)));
                }
            }
        }

        [JsonIgnore]
        public string SmallIconDisplay
        {
            get => string.IsNullOrEmpty(_smallIcon) ? "None" : _smallIcon;
            set => SmallIcon = value == "None" ? string.Empty : value;
        }

        [JsonIgnore]
        public string LargeIconDisplay
        {
            get => string.IsNullOrEmpty(_largeIcon) ? "None" : _largeIcon;
            set => LargeIcon = value == "None" ? string.Empty : value;
        }

        public ObservableCollection<VariantMaterial> Materials { get; set; } = new();

        [JsonIgnore]
        public List<string> SmallIconOptions { get; set; } = new();

        [JsonIgnore]
        public List<string> LargeIconOptions { get; set; } = new();

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            if (!IsLoading) SaveRequested?.Invoke();
        }

        public void RefreshOptions(IEnumerable<string> textures)
        {
            List<string> options = new() { "None" };
            if (textures != null)
            {
                foreach (string texture in textures)
                {
                    options.Add(texture);
                }
            }
            SmallIconOptions = new List<string>(options);
            LargeIconOptions = new List<string>(options);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SmallIconOptions)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LargeIconOptions)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SmallIconDisplay)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LargeIconDisplay)));
        }

        public void Attach(Action saveRequested)
        {
            SaveRequested = saveRequested;
            foreach (VariantMaterial material in Materials)
            {
                material.SaveRequested = saveRequested;
            }
        }

        public void Detach()
        {
            SaveRequested = null;
            foreach (VariantMaterial material in Materials)
            {
                material.SaveRequested = null;
            }
        }

        public CosmeticVariant Clone()
        {
            CosmeticVariant clone = new()
            {
                Name = Name,
                SmallIcon = SmallIcon,
                LargeIcon = LargeIcon,
                IsLoading = true
            };
            foreach (VariantMaterial material in Materials)
            {
                clone.Materials.Add(material.Clone());
            }
            return clone;
        }
    }

    public class VariantMaterial : INotifyPropertyChanged
    {
        [JsonIgnore]
        public bool IsLoading { get; set; } = true;

        [JsonIgnore]
        public Action SaveRequested { get; set; }

        public string Name { get; set; } = string.Empty;

        private string _selectedDiffuse = string.Empty;
        public string SelectedDiffuse
        {
            get => _selectedDiffuse;
            set
            {
                string newValue = value ?? string.Empty;
                if (_selectedDiffuse != newValue)
                {
                    _selectedDiffuse = newValue;
                    OnPropertyChanged();
                }
            }
        }

        private string _selectedMask = string.Empty;
        public string SelectedMask
        {
            get => _selectedMask;
            set
            {
                string newValue = value ?? string.Empty;
                if (_selectedMask != newValue)
                {
                    _selectedMask = newValue;
                    OnPropertyChanged();
                }
            }
        }

        private string _selectedNormal = string.Empty;
        public string SelectedNormal
        {
            get => _selectedNormal;
            set
            {
                string newValue = value ?? string.Empty;
                if (_selectedNormal != newValue)
                {
                    _selectedNormal = newValue;
                    OnPropertyChanged();
                }
            }
        }

        private string _selectedSpecular = string.Empty;
        public string SelectedSpecular
        {
            get => _selectedSpecular;
            set
            {
                string newValue = value ?? string.Empty;
                if (_selectedSpecular != newValue)
                {
                    _selectedSpecular = newValue;
                    OnPropertyChanged();
                }
            }
        }

        private List<string> _textureOptions = new();
        [JsonIgnore]
        public List<string> TextureOptions
        {
            get => _textureOptions;
            set
            {
                _textureOptions = value ?? new List<string>();
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TextureOptions)));
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            if (!IsLoading) SaveRequested?.Invoke();
        }

        public VariantMaterial Clone()
        {
            VariantMaterial clone = (VariantMaterial)MemberwiseClone();
            clone.SaveRequested = null;
            clone.IsLoading = true;
            clone.TextureOptions = new List<string>(_textureOptions);
            return clone;
        }
    }
}
