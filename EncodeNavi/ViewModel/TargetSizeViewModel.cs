using EncodeNavi.Recommendation;
using EncodeNavi.Settings;
using YukkuriMovieMaker.Commons;

namespace EncodeNavi.ViewModel
{
    internal class TargetSizeViewModel : Bindable, IDisposable
    {
        private double defaultMin;
        private double defaultMax;
        private SizeUnit rangeUnit;

        private EncodeNaviSettings Settings { get; } = EncodeNaviSettings.Default;

        public TargetSizeViewModel()
        {
            ResetRange();
            SettingsWatcher.Changed += SettingsWatcher_Changed;
        }

        public double Value
        {
            get => Settings.TargetSize;
            set
            {
                if (Settings.TargetSize == value)
                    return;
                Settings.TargetSize = value;
                Settings.Save();
            }
        }

        public SizeUnit Unit
        {
            get => Settings.TargetSizeUnit;
            set
            {
                var current = Settings.TargetSizeUnit;
                if (current == value)
                    return;
                var converted = Settings.TargetSize * current.GetBytesPerUnit() / value.GetBytesPerUnit();
                Settings.TargetSize = value == SizeUnit.GB ? Math.Max(0.01, Math.Round(converted, 2)) : Math.Max(1, Math.Round(converted));
                Settings.TargetSizeUnit = value;
                Settings.Save();
            }
        }

        public string StringFormat => Unit == SizeUnit.GB ? "F2" : "F0";

        public double DefaultMin
        {
            get => defaultMin;
            set => Set(ref defaultMin, value);
        }

        public double DefaultMax
        {
            get => defaultMax;
            set => Set(ref defaultMax, value);
        }

        public double Delta => Unit switch
        {
            SizeUnit.KB => 100,
            SizeUnit.GB => 0.1,
            _ => 10,
        };

        public void Dispose() => SettingsWatcher.Changed -= SettingsWatcher_Changed;

        private void SettingsWatcher_Changed(object? sender, EventArgs e)
        {
            if (rangeUnit != Unit)
                ResetRange();
            OnPropertyChanged(nameof(Unit));
            OnPropertyChanged(nameof(StringFormat));
            OnPropertyChanged(nameof(Delta));
            OnPropertyChanged(nameof(Value));
        }

        private void ResetRange()
        {
            rangeUnit = Unit;
            DefaultMin = Unit switch
            {
                SizeUnit.KB => 100,
                SizeUnit.GB => 0.1,
                _ => 10,
            };
            DefaultMax = Unit switch
            {
                SizeUnit.KB => 100000,
                SizeUnit.GB => 10,
                _ => 2000,
            };
        }
    }
}
