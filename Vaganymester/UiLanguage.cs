using System.IO;
using System.Windows.Markup;

namespace Vaganymester;

internal static class UiLanguage
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vaganymester");
    private static readonly string SettingsFile = Path.Combine(SettingsDirectory, "language.txt");

    public static bool IsEnglish { get; set; }

    public static string Text(string hungarian, string english) => IsEnglish ? english : hungarian;

    public static void Load()
    {
        try
        {
            IsEnglish = File.ReadAllText(SettingsFile).Trim() == "en";
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(SettingsFile, IsEnglish ? "en" : "hu");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

[MarkupExtensionReturnType(typeof(string))]
public sealed class LocalizedExtension : MarkupExtension
{
    public string Hungarian { get; set; } = "";
    public string English { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) => UiLanguage.Text(Hungarian, English);
}
