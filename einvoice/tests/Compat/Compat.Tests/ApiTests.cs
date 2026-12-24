using System.Text;
using Mono.Cecil;

namespace Compat.Tests;

/// <summary>
/// Compares everything a caller can see (public and protected members, parameter names, default values,
/// enum numbers, attributes) with the released assemblies. Additions are allowed, anything else fails.
/// </summary>
[TestClass]
public class ApiTests
{
    // Attributes written by the compiler or that describe the assembly, not the contract.
    private static readonly HashSet<string> IgnoredAttributes = new HashSet<string>
    {
        "System.Runtime.CompilerServices.CompilerGeneratedAttribute",
        "System.Runtime.CompilerServices.AsyncStateMachineAttribute",
        "System.Diagnostics.DebuggerStepThroughAttribute",
        "System.Diagnostics.DebuggerBrowsableAttribute"
    };

    [TestMethod]
    [DataRow("zugferd-csharp", "s2industries.ZUGFeRD.dll", "EveryInvoice", "netstandard2.0")]
    [DataRow("zugferd-csharp", "s2industries.ZUGFeRD.dll", "EveryInvoice", "netstandard2.1")]
    [DataRow("zugferd-csharp", "s2industries.ZUGFeRD.dll", "EveryInvoice", "net461")]
    [DataRow("zugferd-csharp", "s2industries.ZUGFeRD.dll", "EveryInvoice", "net48")]
    [DataRow("zugferd-csharp", "s2industries.ZUGFeRD.dll", "EveryInvoice", "net8.0")]
    [DataRow("zugferd.pdf-csharp", "s2industries.ZUGFeRD.PDF.dll", "EveryInvoice.Pdf", "netstandard2.0")]
    [DataRow("zugferd.pdf-csharp", "s2industries.ZUGFeRD.PDF.dll", "EveryInvoice.Pdf", "netstandard2.1")]
    [DataRow("zugferd.pdf-csharp", "s2industries.ZUGFeRD.PDF.dll", "EveryInvoice.Pdf", "net462")]
    [DataRow("zugferd.pdf-csharp", "s2industries.ZUGFeRD.PDF.dll", "EveryInvoice.Pdf", "net48")]
    [DataRow("zugferd.pdf-csharp", "s2industries.ZUGFeRD.PDF.dll", "EveryInvoice.Pdf", "net8.0")]
    public void NothingPublicWasRemovedOrChanged(string oldPackage, string oldFile, string project, string framework)
    {
        string oldPath = Path.Combine(Paths.PackageRoot, oldPackage, "18.0.1", "lib", framework, oldFile);
        string newPath = Path.Combine(Paths.Root, "src", project, "bin", Paths.Configuration, framework, project + ".dll");

        SortedSet<string> before = PublicApi(oldPath);
        SortedSet<string> after = PublicApi(newPath);
        Assert.IsTrue(before.Count > (oldPackage == "zugferd-csharp" ? 2700 : 12), "Only " + before.Count + " entries read from " + oldPath);

        string[] missing = before.Except(after).ToArray();
        string[] added = after.Except(before).ToArray();
        Console.WriteLine(project + " " + framework + ": " + before.Count + " entries, " + missing.Length + " missing or changed, " + added.Length + " added");
        foreach (string entry in added)
        {
            Console.WriteLine("  added " + entry);
        }
        Assert.AreEqual(0, missing.Length, "Missing or changed:\n" + string.Join("\n", missing.Take(50)));
    }

    /// <summary>The test must be able to fail: a member that only one side has is reported.</summary>
    [TestMethod]
    public void TheComparisonSeesADifference()
    {
        SortedSet<string> core = PublicApi(Path.Combine(Paths.PackageRoot, "zugferd-csharp", "18.0.1", "lib", "net8.0", "s2industries.ZUGFeRD.dll"));
        SortedSet<string> pdf = PublicApi(Path.Combine(Paths.PackageRoot, "zugferd.pdf-csharp", "18.0.1", "lib", "net8.0", "s2industries.ZUGFeRD.PDF.dll"));
        Assert.AreEqual(core.Count, core.Except(pdf).Count());
        Assert.IsTrue(core.Any(e => e.Contains("InvoiceDescriptor::Save(") && e.Contains("version = 230")), "Default values must be part of an entry.");
        Assert.IsTrue(core.Any(e => e.Contains("InvoiceType::CreditNote = ")), "Enum numbers must be part of an entry.");
    }

    private static SortedSet<string> PublicApi(string path)
    {
        SortedSet<string> result = new SortedSet<string>(StringComparer.Ordinal);
        using AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(path);
        foreach (TypeDefinition type in assembly.MainModule.GetTypes().Where(IsVisible))
        {
            string kind = type.IsEnum ? "enum" : type.IsInterface ? "interface" : type.IsValueType ? "struct" : "class";
            string flags = (type.IsAbstract ? " abstract" : "") + (type.IsSealed ? " sealed" : "");
            result.Add(kind + flags + " " + type.FullName + " : " + type.BaseType?.FullName + Attributes(type));
            foreach (InterfaceImplementation implemented in type.Interfaces)
            {
                result.Add(type.FullName + " implements " + implemented.InterfaceType.FullName);
            }
            foreach (FieldDefinition field in type.Fields.Where(f => f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly))
            {
                string value = field.HasConstant ? " = " + field.Constant : "";
                result.Add("field " + (field.IsStatic ? "static " : "") + (field.IsInitOnly ? "readonly " : "") + field.FullName + value + Attributes(field));
            }
            foreach (PropertyDefinition property in type.Properties.Where(p => IsVisible(p.GetMethod) || IsVisible(p.SetMethod)))
            {
                // one entry each, so that a new setter is an addition and a lost one is missing
                foreach (MethodDefinition accessor in new[] { property.GetMethod, property.SetMethod }.Where(IsVisible))
                {
                    result.Add("property " + property.FullName + (accessor == property.GetMethod ? " get" : " set") + Attributes(property));
                }
            }
            foreach (MethodDefinition method in type.Methods.Where(IsVisible))
            {
                result.Add("method " + Describe(method));
            }
        }
        return result;
    }

    private static string Describe(MethodDefinition method)
    {
        StringBuilder text = new StringBuilder();
        text.Append(method.IsPublic ? "public " : "protected ");
        text.Append(method.IsStatic ? "static " : "").Append(method.IsAbstract ? "abstract " : "");
        text.Append(method.IsVirtual ? "virtual " : "").Append(method.IsFinal ? "final " : "").Append(method.IsNewSlot ? "newslot " : "");
        text.Append(method.ReturnType.FullName).Append(' ').Append(method.DeclaringType.FullName).Append("::").Append(method.Name);
        foreach (GenericParameter parameter in method.GenericParameters)
        {
            text.Append('<').Append(parameter.Name).Append(' ').Append(parameter.Attributes)
                .Append(string.Join("+", parameter.Constraints.Select(c => c.ConstraintType.FullName))).Append('>');
        }
        text.Append('(');
        text.Append(string.Join(", ", method.Parameters.Select(p =>
            (p.IsOut ? "out " : "") + p.ParameterType.FullName + " " + p.Name +
            (p.HasConstant ? " = " + (p.Constant ?? "null") : p.IsOptional ? " optional" : "") + Attributes(p))));
        return text.Append(')').Append(Attributes(method)).ToString();
    }

    private static string Attributes(ICustomAttributeProvider provider)
    {
        string[] found = provider.CustomAttributes
            .Where(a => !IgnoredAttributes.Contains(a.AttributeType.FullName))
            .Select(a => a.AttributeType.FullName + "(" + string.Join(",", a.ConstructorArguments.Select(Argument)) + ")")
            .OrderBy(a => a, StringComparer.Ordinal).ToArray();
        return found.Length == 0 ? "" : " [" + string.Join("; ", found) + "]";
    }

    private static string Argument(CustomAttributeArgument argument)
    {
        return argument.Value is CustomAttributeArgument[] list
            ? "{" + string.Join(",", list.Select(Argument)) + "}"
            : Convert.ToString(argument.Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool IsVisible(TypeDefinition type)
    {
        return type.IsNested
            ? (type.IsNestedPublic || type.IsNestedFamily || type.IsNestedFamilyOrAssembly) && IsVisible(type.DeclaringType)
            : type.IsPublic;
    }

    private static bool IsVisible(MethodDefinition method)
    {
        return method != null && (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly);
    }
}
