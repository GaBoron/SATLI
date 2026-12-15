using Microsoft.UI.Xaml.Markup;

namespace Satli_Gui.Localization;

/// <summary>Resolves strings for the UI language selected when SATLI starts.</summary>
[MarkupExtensionReturnType(ReturnType = typeof(string))]
public sealed class LocExtension : MarkupExtension
{
    public string Key { get; set; } = string.Empty;

    protected override object ProvideValue() => Key == "UiLanguageTag"
        ? UiText.LanguageTag
        : UiText.Get(Key);
}
