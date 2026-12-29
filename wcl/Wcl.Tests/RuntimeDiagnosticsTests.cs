using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class RuntimeDiagnosticsTests
{
    [WclTemplatePart("PART_Required", typeof(WclTextBlock), IsRequired = true)]
    private sealed class DiagnosticControl : WclControl { }

    [Fact]
    public void TemplateDiagnosticChangesArePublishedAsImmutableSnapshots()
    {
        var control = new DiagnosticControl();
        var notifications = 0;
        control.TemplateDiagnosticsChanged += (_, _) => notifications++;

        control.Template = new WclControlTemplate(_ => new WclBorder());

        var first = Assert.Single(control.TemplateDiagnostics);
        Assert.Equal(WclRuntimeDiagnosticCodes.MissingRequiredTemplatePart, first.Code);
        Assert.Equal(WclDiagnosticSeverity.Warning, first.Severity);
        Assert.Throws<NotSupportedException>(() =>
            ((IList<WclRuntimeDiagnostic>)control.TemplateDiagnostics).Clear());

        control.Template = new WclControlTemplate(_ =>
            new WclTextBlock { Name = "PART_Required" });

        Assert.Empty(control.TemplateDiagnostics);
        Assert.Equal(2, notifications);
    }

    [Fact]
    public void DuplicateTemplateNamesThrowAnExceptionWithStructuredError()
    {
        var first = new WclTextBlock { Name = "PART_Duplicate" };
        var second = new WclBorder { Name = "PART_Duplicate" };
        var root = new WclStackPanel();
        root.AddChild(first);
        root.AddChild(second);

        var exception = Assert.Throws<WclTemplateValidationException>(() =>
            WclNameScope.CreateFromVisualTree(root));

        Assert.Equal(WclRuntimeDiagnosticCodes.DuplicateTemplateName, exception.Diagnostic.Code);
        Assert.Equal(WclDiagnosticSeverity.Error, exception.Diagnostic.Severity);
        Assert.Equal("PART_Duplicate", exception.Diagnostic.Subject);
    }

    [Fact]
    public void NullTemplateRootThrowsAnExceptionWithStructuredError()
    {
        var template = new WclControlTemplate(_ => null!);
        var exception = Assert.Throws<WclTemplateValidationException>(() => template.Build(new WclControl()));

        Assert.Equal(WclRuntimeDiagnosticCodes.MissingTemplateRoot, exception.Diagnostic.Code);
        Assert.Equal(WclDiagnosticSeverity.Error, exception.Diagnostic.Severity);
    }

    [Fact]
    public void DiagnosticCodesAreStableAndDistinct()
    {
        Assert.Equal("WCLTPL001", WclRuntimeDiagnosticCodes.MissingRequiredTemplatePart);
        Assert.Equal("WCLTPL002", WclRuntimeDiagnosticCodes.TemplatePartTypeMismatch);
        Assert.Equal("WCLTPL003", WclRuntimeDiagnosticCodes.DuplicateTemplateName);
        Assert.Equal("WCLTPL004", WclRuntimeDiagnosticCodes.MissingTemplateRoot);
        Assert.NotEqual(
            WclRuntimeDiagnosticCodes.MissingRequiredTemplatePart,
            WclRuntimeDiagnosticCodes.TemplatePartTypeMismatch);
    }
}
