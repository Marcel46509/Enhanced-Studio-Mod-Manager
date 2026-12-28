using System.ComponentModel;

namespace RobloxStudioModManager.WPF
{
    internal sealed class FlagRow : INotifyPropertyChanged
    {
        public FlagRow(FVariable flag, bool isOverridden) => (Flag, IsOverridden) = (flag, isOverridden);

        public event PropertyChangedEventHandler PropertyChanged;
        public FVariable Flag { get; }
        public bool IsOverridden { get; }
        public string Name => Flag.Name;
        public string Type => Flag.Type;
        public string[] Choices => Type.EndsWith("Flag") ? new[] { "true", "false" } : new string[0];

        public string Value
        {
            get => Flag.Value;
            set
            {
                bool valid = value != null
                    && (!Type.EndsWith("Flag") || bool.TryParse(value, out _))
                    && (!Type.EndsWith("Int") || int.TryParse(value, out _));

                if (valid && value != Flag.Value)
                    Flag.SetValue(value);

                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            }
        }
    }
}