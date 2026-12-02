namespace GameOasis.Shared.UniversalForms;
using System.Reflection;

public static class FormResources
{
    public static FormDefinition Load(Assembly assembly,string fileName)
    {
        var names=assembly.GetManifestResourceNames().Where(n=>n.EndsWith("."+fileName,StringComparison.Ordinal)).ToArray();
        if(names.Length!=1) throw new InvalidOperationException("Expected one embedded form: "+fileName);
        using var stream=assembly.GetManifestResourceStream(names[0])!;using var reader=new StreamReader(stream);
        return FormDefinition.Parse(reader.ReadToEnd());
    }
}
