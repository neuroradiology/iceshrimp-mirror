using System.Globalization;
using Blazored.LocalStorage;

namespace Iceshrimp.Frontend.Core.Miscellaneous;

public class LocaleHelper(ISyncLocalStorageService localStorage)
{
    private ISyncLocalStorageService LocalStorage { get; } = localStorage;

    public static (CultureInfo Culture, string DisplayName)[] AvailableCultures { get; } =
    [
        (new CultureInfo("en-150"), "English"), (new CultureInfo("fr"), "Français"),
    ];

    public static readonly string[] DateFormats       = ["dd/MM/yyyy", "MM/dd/yyyy", "yyyy-MM-dd"];
    public static readonly string[] DecimalSeparators = [".", ","];
    public static readonly string[] GroupSeparators   = [".", ",", "\u00A0", ""];

    public class LocaleSettings
    {
        public string Language
        {
            get => AvailableCultures.Any(c => c.Culture.Name == field) || field == "followBrowser"
                ? field
                : "followBrowser";
            set;
        } = "followBrowser";

        public string DateFormat
        {
            get => DateFormats.Contains(field) ? field : "followLanguage";
            set;
        } = "followLanguage";

        public string DecimalSeparator
        {
            get => DecimalSeparators.Contains(field) ? field : "followLanguage";
            set;
        } = "followLanguage";

        public string GroupSeparator
        {
            get => GroupSeparators.Contains(field) ? field : "followLanguage";
            set;
        } = "followLanguage";
    }

    public CultureInfo LoadCulture()
    {
        var         storedCulture = GetStoredCulture();
        CultureInfo culture;

        try
        {
            culture = new CultureInfo(storedCulture.Language);
        }
        catch (CultureNotFoundException)
        {
            culture = CultureInfo.CurrentUICulture;
        }

        if (storedCulture is { DateFormat: "followLanguage", DecimalSeparator: "followLanguage", GroupSeparator: "followLanguage"}) return culture;

        var customCulture = (CultureInfo)culture.Clone();
        
        if (storedCulture.DateFormat is not "followLanguage")
            customCulture.DateTimeFormat.ShortDatePattern = storedCulture.DateFormat;

        if (storedCulture.DecimalSeparator is not "followLanguage")
            customCulture.NumberFormat.NumberDecimalSeparator = storedCulture.DecimalSeparator;

        if (storedCulture.GroupSeparator is not "followLanguage")
            customCulture.NumberFormat.NumberGroupSeparator = storedCulture.GroupSeparator;

        return customCulture;
    }

    public void StoreCulture(LocaleSettings settings)
    {
        LocalStorage.SetItem("blazorCulture", new LocaleSettings
        {
            Language         = settings.Language,
            DateFormat       = settings.DateFormat,
            DecimalSeparator = settings.DecimalSeparator,
            GroupSeparator   = settings.GroupSeparator
        });
    }

    public LocaleSettings GetStoredCulture()
    {
        return LocalStorage.GetItem<LocaleSettings>("blazorCulture") ?? new LocaleSettings();
    }
}
