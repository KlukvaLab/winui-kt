using Wcl.Runtime;
using Xunit;

namespace Wcl.Tests;

public sealed class TemplatePartTests
{
    [WclTemplatePart("PART_Label", typeof(WclTextBlock), IsRequired = true)]
    [WclTemplatePart("PART_OptionalIcon", typeof(WclBorder))]
    private sealed class LabelControl : WclControl
    {
        public int ApplyCount { get; private set; }
        public bool? WasValidDuringApply { get; private set; }
        public WclTextBlock? Label { get; private set; }

        protected override void OnApplyTemplate()
        {
            ApplyCount++;
            WasValidDuringApply = TemplatePartValidationIssues.Count == 0;
            Label = GetTemplateChild<WclTextBlock>("PART_Label");
        }
    }

    [Fact]
    public void RequiredAndOptionalPartsValidateAfterNamescopeIsBuilt()
    {
        var control = new LabelControl();
        var label = new WclTextBlock { Name = "PART_Label", Text = "Ready" };
        var root = new WclStackPanel();
        root.AddChild(label);

        control.Template = new WclControlTemplate(_ => root);

        Assert.Empty(control.TemplatePartValidationIssues);
        Assert.True(control.WasValidDuringApply);
        Assert.Same(label, control.Label);
        Assert.Equal(1, control.ApplyCount);
    }

    [Fact]
    public void MissingRequiredPartProducesStructuredIssueButDoesNotAbortTemplateApplication()
    {
        var control = new LabelControl();
        control.Template = new WclControlTemplate(_ =>
            new WclTextBlock { Name = "PART_Unrelated" });

        var issue = Assert.Single(control.TemplatePartValidationIssues);
        Assert.Equal("PART_Label", issue.Name);
        Assert.Equal(typeof(WclTextBlock), issue.ExpectedType);
        Assert.Null(issue.ActualType);
        Assert.Equal(WclTemplatePartValidationIssueKind.MissingRequired, issue.Kind);
        Assert.Contains("was not found", issue.Message, StringComparison.Ordinal);
        var diagnostic = Assert.Single(control.TemplateDiagnostics);
        Assert.Equal(WclRuntimeDiagnosticCodes.MissingRequiredTemplatePart, diagnostic.Code);
        Assert.Equal(WclDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("PART_Label", diagnostic.Subject);
        Assert.False(control.WasValidDuringApply);
        Assert.Equal(1, control.ApplyCount);
    }

    [Fact]
    public void WrongPartTypeProducesStructuredIssue()
    {
        var control = new LabelControl();
        control.Template = new WclControlTemplate(_ =>
            new WclBorder { Name = "PART_Label" });

        var issue = Assert.Single(control.TemplatePartValidationIssues);
        Assert.Equal("PART_Label", issue.Name);
        Assert.Equal(typeof(WclTextBlock), issue.ExpectedType);
        Assert.Equal(typeof(WclBorder), issue.ActualType);
        Assert.Equal(WclTemplatePartValidationIssueKind.TypeMismatch, issue.Kind);
        var diagnostic = Assert.Single(control.TemplateDiagnostics);
        Assert.Equal(WclRuntimeDiagnosticCodes.TemplatePartTypeMismatch, diagnostic.Code);
        Assert.Equal(WclDiagnosticSeverity.Warning, diagnostic.Severity);
    }

    [Fact]
    public void ClearingTemplateClearsValidationIssuesAndStillRunsApplyHook()
    {
        var control = new LabelControl();
        control.Template = new WclControlTemplate(_ => new WclTextBlock());
        Assert.Single(control.TemplatePartValidationIssues);

        control.Template = null;

        Assert.Empty(control.TemplatePartValidationIssues);
        Assert.Empty(control.TemplateDiagnostics);
        Assert.Equal(2, control.ApplyCount);
        Assert.True(control.WasValidDuringApply);
    }

    [Fact]
    public void TemplatePartAttributeRejectsNonVisualTypes()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            new WclTemplatePartAttribute("PART_Invalid", typeof(string)));

        Assert.Contains("derive from UIElement", exception.Message, StringComparison.Ordinal);
    }
}
