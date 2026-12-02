namespace GameOasis.Shared.UniversalForms;
using System.Globalization;

public static class FormEditing
{
    public static string ToggleBoolean(string value) => (!(bool.TryParse(value,out var current) && current)).ToString().ToLowerInvariant();
    public static string StepInteger(string value,int step,int? minimum,int? maximum)
    { _ = int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out var current); return Math.Clamp((long)current+step,minimum ?? int.MinValue,maximum ?? int.MaxValue).ToString(CultureInfo.InvariantCulture); }
    public static string LimitText(string value,int maximum) => value.Length <= maximum ? value : value[..maximum];
}
