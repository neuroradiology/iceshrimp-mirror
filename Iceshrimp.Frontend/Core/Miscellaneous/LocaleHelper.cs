using System.Globalization;
using Blazored.LocalStorage;

namespace Iceshrimp.Frontend.Core.Miscellaneous;

public class LocaleHelper(ISyncLocalStorageService localStorage)
{
    private ISyncLocalStorageService LocalStorage { get; } = localStorage;

    public static (CultureInfo Culture, string DisplayName)[] AvailableCultures { get; } =
    [
        (new CultureInfo("en-150"), "English"),
        (new CultureInfo("fr"), "Français"),
    ];

    public static readonly string[] DateFormats = ["dd/MM/yyyy", "MM/dd/yyyy", "yyyy-MM-dd"];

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
            get => DateFormats.Contains(field) ? field : "";
            set;
        } = "";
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

        if (storedCulture.DateFormat is "") return culture;

        var customCulture = (CultureInfo)culture.Clone();
        customCulture.DateTimeFormat.ShortDatePattern = DateFormats.Contains(storedCulture.DateFormat)
            ? storedCulture.DateFormat
            : customCulture.DateTimeFormat.ShortDatePattern;
        return customCulture;
    }

    public void StoreCulture(LocaleSettings culture)
    {
        LocalStorage.SetItem("blazorCulture", culture);
    }

    public LocaleSettings GetStoredCulture()
    {
        return LocalStorage.GetItem<LocaleSettings>("blazorCulture") ?? new LocaleSettings();
    }
}
