using System.ComponentModel;
using System.Runtime.CompilerServices;
using GammaToggleApp.Models;

namespace GammaToggleApp.ViewModels;

public sealed class ProfileItemViewModel : INotifyPropertyChanged
{
    private string _name;
    private int _gammaOne;
    private int _gammaTwo;
    private bool _useFirstGamma;
    private bool _isActive;
    private bool _darkCornerBoost;
    private int _shadowBoostLevel;
    private ColorCorrection _color;
    private bool _isDefaultDesktop;
    private string _attachedProcesses;

    public ProfileItemViewModel(GammaProfile profile, bool isActive)
    {
        Id = profile.Id;
        BassLevel = profile.BassLevel;
        _name = profile.Name;
        _gammaOne = profile.GammaOne;
        _gammaTwo = profile.GammaTwo;
        _useFirstGamma = profile.UseFirstGamma;
        _isActive = isActive;
        _darkCornerBoost = profile.DarkCornerBoost;
        _shadowBoostLevel = profile.ShadowBoostLevel;
        _color = new ColorCorrection(profile.Red, profile.Green, profile.Blue, profile.ShadowContrast).Normalize();
        _isDefaultDesktop = profile.IsDefaultDesktop;
        _attachedProcesses = profile.AttachedProcesses ?? string.Empty;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public int BassLevel { get; set; }

    public Guid Id { get; }

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
            {
                return;
            }

            _name = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Subtitle));
        }
    }

    public int GammaOne
    {
        get => _gammaOne;
        set
        {
            var clamped = GammaValues.Clamp(value);
            if (_gammaOne == clamped)
            {
                return;
            }

            _gammaOne = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Subtitle));
            OnPropertyChanged(nameof(GammaOneExponentText));
        }
    }

    public int GammaTwo
    {
        get => _gammaTwo;
        set
        {
            var clamped = GammaValues.Clamp(value);
            if (_gammaTwo == clamped)
            {
                return;
            }

            _gammaTwo = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Subtitle));
            OnPropertyChanged(nameof(GammaTwoExponentText));
        }
    }

    public bool UseFirstGamma
    {
        get => _useFirstGamma;
        set
        {
            if (_useFirstGamma == value)
            {
                return;
            }

            _useFirstGamma = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Subtitle));
            OnPropertyChanged(nameof(ActiveSlotLabel));
        }
    }

    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive == value)
            {
                return;
            }

            _isActive = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ActiveSlotLabel));
        }
    }

    public int ActiveGammaValue => UseFirstGamma ? GammaOne : GammaTwo;

    public string GammaOneExponentText => $"γ = {GammaValues.ToExponent(GammaOne):0.##}";

    public string GammaTwoExponentText => $"γ = {GammaValues.ToExponent(GammaTwo):0.##}";

    public string ActiveSlotLabel => UseFirstGamma ? "гамма 1" : "гамма 2";

    public string Subtitle => $"{GammaOne} / {GammaTwo} · сейчас {(UseFirstGamma ? "1" : "2")}";

    public bool DarkCornerBoost
    {
        get => _darkCornerBoost;
        set
        {
            if (_darkCornerBoost == value)
            {
                return;
            }

            _darkCornerBoost = value;
            OnPropertyChanged();
        }
    }

    public int ShadowBoostLevel
    {
        get => _shadowBoostLevel;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (_shadowBoostLevel == clamped)
            {
                return;
            }

            _shadowBoostLevel = clamped;
            OnPropertyChanged();
        }
    }

    public ColorCorrection Color
    {
        get => _color;
        set
        {
            var normalized = value.Normalize();
            if (_color == normalized)
            {
                return;
            }

            _color = normalized;
            OnPropertyChanged();
        }
    }

    public bool IsDefaultDesktop
    {
        get => _isDefaultDesktop;
        set
        {
            if (_isDefaultDesktop == value)
            {
                return;
            }

            _isDefaultDesktop = value;
            OnPropertyChanged();
        }
    }

    public string AttachedProcesses
    {
        get => _attachedProcesses;
        set
        {
            if (_attachedProcesses == value)
            {
                return;
            }

            _attachedProcesses = value ?? string.Empty;
            OnPropertyChanged();
        }
    }

    public GammaProfile ToModel() =>
        new()
        {
            Id = Id,
            Name = Name.Trim(),
            GammaOne = GammaOne,
            GammaTwo = GammaTwo,
            UseFirstGamma = UseFirstGamma,
            DarkCornerBoost = DarkCornerBoost,
            ShadowBoostLevel = ShadowBoostLevel,
            Red = Color.Red,
            Green = Color.Green,
            Blue = Color.Blue,
            ShadowContrast = Color.ShadowContrast,
            IsDefaultDesktop = IsDefaultDesktop,
            BassLevel = BassLevel,
            AttachedProcesses = AttachedProcesses.Trim()
        };

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
