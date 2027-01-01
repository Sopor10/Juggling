using System.Text.RegularExpressions;
using FluentAssertions;

namespace Siteswaps.Generator.Test.Components.SiteswapLab;

[TestFixture]
public class SiteswapLabPageTests
{
    [Test]
    public void Page_Exposes_Route_And_Renders_Cells_Without_Prototype_Tabs()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );

        page.Should().Contain("@page \"/siteswap-lab\"");
        page.Should().NotContain("lab-card-heading");
        page.Should().NotContain("Direct manipulation");
        page.Should().NotContain("Precise");
        page.Should().NotContain("lab-concept");
        page.Should().NotContain("Landing first");
        page.Should().NotContain("Sequence first");
        page.Should().NotContain("role=\"tablist\"");
        page.Should().NotContain("role=\"tabpanel\"");
        page.Should().NotContain("lab-tab-");
        page.Should().NotContain("lab-panel-");
    }

    [Test]
    public void Page_Uses_Accessible_Steppers_And_Conditional_Jif_Error()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        var stepper = ReadGeneratorSource(
            Path.Combine("Components", "WizardPage", "Controls", "PeriodStepper.razor")
        );

        stepper.Should().Contain("type=\"number\"");
        stepper
            .Should()
            .Contain(
                "<label class=\"wizard-sr-only\" for=\"@_inputId\">@ValueAccessibleName</label>"
            );
        stepper.Should().Contain("disabled=\"@(Value <= Min)\"");
        stepper.Should().Contain("disabled=\"@(Value >= Max)\"");
        page.Should()
            .Contain(
                "<JugglerPicker Value=\"_direct.People.Count\" ValueChanged=\"SetPersonCount\""
            );
        page.Should().Contain("<PeriodStepper Value=\"_direct.Period\" ValueChanged=\"SetPeriod\"");
        page.Should()
            .Contain(
                "role=\"alert\">Dieses Muster hat keinen periodisch darstellbaren JIF-Prop-Fluss: @_passingJifError</p>"
            );
    }

    [Test]
    public void Reusable_Stepper_Owns_Its_Screenreader_Only_Style()
    {
        var css = ReadGeneratorSource(
            Path.Combine("Components", "WizardPage", "Controls", "PeriodStepper.razor.css")
        );
        var wizard = ReadGeneratorSource(
            Path.Combine("Components", "WizardPage", "WizardPage.razor")
        );
        var feedingWorkflow = ReadGeneratorSource(
            Path.Combine("Components", "GenerationWorkflow", "ConfiguredGenerationWorkflow.razor")
        );

        css.Should().Contain(".wizard-sr-only");
        css.Should().Contain("position: absolute");
        css.Should().Contain("width: 1px");
        css.Should().Contain("height: 1px");
        css.Should().Contain("overflow: hidden");
        css.Should().Contain("clip: rect(0, 0, 0, 0)");
        css.Should().Contain("white-space: nowrap");
        wizard.Should().Contain("<PeriodStepper Value=\"State.Period.Value\"");
        feedingWorkflow.Should().Contain("<PeriodStepper Value=\"State.Period.Value\"");
    }

    [Test]
    public void Cells_Uses_Interactive_TimeZones_And_Shared_Display_Settings()
    {
        var page = ReadGeneratorSource(
                Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
            )
            .Replace("\r\n", "\n", StringComparison.Ordinal);

        page.Should().Contain("class=\"lab-timezone-table\"");
        page.Should().Contain("class=\"lab-timezone-row\"");
        page.Should().Contain("class=\"lab-timezone-marker\"");
        page.Should().Contain("lab-timezone-cell-active");
        page.Should().Contain("aria-expanded=\"@(_showTimeZoneHelp ? \"true\" : \"false\")\"");
        page.Should().Contain("@onclick=\"() => CycleTimeZone(personIndex)\"");
        page.Should().Contain("_direct.CycleTimeZone(person);");
        page.Should().Contain("RelabelSolverFilters();");
        page.Should()
            .Contain(
                "<FeedingThrowDisplayModeToggle Mode=\"_throwDisplayMode\" ModeChanged=\"OnThrowDisplayModeChanged\" />"
            );
        page.Should().Contain("<PassingPatternTable Rows=\"LabTableRows\"");
        page.Should().Contain("<PassingThrowEditor");
        page.Should().Contain("<PassistAnimation");
    }

    [Test]
    public void Cells_Renders_Four_Step_Wizard_And_Initializes_Throws_On_Entry()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        page.Should().Contain("<ProgressDots Total=\"4\"");
        page.Should().Contain("wizard-swipe-hint");
        page.Should().Contain("wizard-sr-only");
        page.Should().Contain("Step {0} / {1}: {2}");
        page.Should().Contain("wizard-next-preview");
        page.Should().Contain("WizardShellSections.Footer");
        for (var step = 0; step < 4; step++)
            page.Should()
                .Contain(
                    $"<WizardStepPanel StepIndex=\"{step}\" IsActive=\"@IsStepActive({step})\">"
                );
        page.Should().Contain("_direct.InitializeThrowsForFirstEntry()");
        page.Should().Contain("ReturnToPeopleStep");
    }

    [Test]
    public void Cells_Timeline_Offset_Is_Driven_Only_By_TimeZone_Phase()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        var css = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor.css")
        );

        page.Should().Contain("data-timezone=\"@phase\"");
        page.Should().NotContain("data-timezone=\"@personTimeZone\"");
        page.Should().Contain("--lab-phase:{phase}");
        page.Should().Contain("--lab-phase-count:{_direct.PhaseCount}");
        page.Should().NotContain("--lab-stagger:{person}");
        css.Should().Contain(".lab-timezone-table");
        css.Should().Contain(".lab-timezone-phase-marker");
        css.Should().Contain(".lab-timezone-row");
        css.Should().Contain(".lab-timezone-marker");
        css.Should().Contain(".lab-timezone-cell-active");
        css.Should().NotContain(".lab-timezone-token");
        css.Should().Contain("var(--lab-phase, 0)");
        css.Should().Contain("var(--lab-phase-count, 1)");
        css.Should().NotContain("var(--lab-stagger");
    }

    [Test]
    public void Cells_Does_Not_Render_Standalone_Landings_Or_Notation_Blocks()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        page.Should().NotContain("lab-status-notation");
        page.Should().NotContain("Passing notation");
        page.Should().NotContain("<h3>Landings</h3>");
        page.Should().NotContain("<h3>Notation</h3>");
        page.Should().NotContain("class=\"lab-selected-landing\"");
    }

    [Test]
    public void Throws_Step_Toolbar_Shows_Rotation_Only()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        var toolbar = page.Split("class=\"lab-overview-toolbar\"", 2)[1].Split("</Toolbar>", 2)[0];

        page.Should().Contain("class=\"lab-overview-toolbar\"");
        page.Should().Contain("class=\"lab-overview-toolbar-group\"");
        page.Should().Contain("class=\"lab-overview-toolbar-label\"");
        page.Should().NotContain("class=\"lab-overview-clubs\"");
        page.Should().NotContain("ClubsLabel");
        page.Should().NotContain("FeedingThrowDisplay.FormatAverage(_direct.Average)");
        toolbar.Should().Contain("class=\"lab-overview-rotation\"");
        toolbar.Should().Contain("Rotate starting position");
        toolbar.Should().NotContain("FeedingThrowDisplayModeToggle");
        toolbar.Should().NotContain("@L[\"Throw display\"]");
        page.Should().NotContain("lab-statusbar");
        page.Should().NotContain("Clubs / average");
    }

    [Test]
    public void Throws_Step_Shows_Starting_Clubs_And_Rotation_Controls()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        var css = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor.css")
        );

        page.Should().Contain("class=\"lab-overview-rotation\"");
        page.Should().Contain("@onclick=\"() => Rotate(1)\"");
        page.Should().Contain("@onclick=\"() => Rotate(-1)\"");
        page.Should().Contain("_direct.Rotate(steps);");
        page.Should().Contain("InvalidateEditedVariant();");
        var table = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "PassingPatternTable.razor")
        );
        table.Should().Contain("StartClubsClass=\"lab-start-props\"");
        page.Should().Contain("CausalStartProps");
        page.Should().Contain("LeftClubs: clubs?.Left");
        page.Should().Contain("RightClubs: clubs?.Right");
        css.Should().Contain(".lab-start-props");
        css.Should().Contain(".lab-rotate");
    }

    [Test]
    public void LandingBeatFor_Marks_Only_Target_Person_Not_Entire_Beat_Column()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );

        page.Should().Contain("SelectedPassingLanding.TargetPerson == person");
        page.Should().Contain("SelectedPassingLanding.TargetBeat");
        page.Should().NotContain("LandingBeatFor(int _)");
    }

    [Test]
    public void Throw_Editor_Uses_A_Separate_Adaptive_Control_And_No_Drag_Handlers()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        var editor = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "PassingThrowEditor.razor")
        );
        var editorCss = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "PassingThrowEditor.razor.css")
        );
        var chip = ReadGeneratorSource(
            Path.Combine("Components", "Feeding", "FeedingThrowChipButton.razor")
        );

        page.Should().Contain("<RowsEditor>").And.Contain("<PassingThrowEditor");
        page.Should().NotContain("EnableDragDrop").And.NotContain("OnChipDrag");
        chip.Should().NotContain("draggable=").And.NotContain("@ondrop");
        editor.Should().Contain("Targets.Count <= 1").And.Contain("aria-pressed=");
        editor.Should().Contain("Increase").And.Contain("Decrease");
        editorCss.Should().Contain("min-width: 44px").And.Contain("min-height: 44px");
        editorCss.Should().Contain("width: 100%");
        editorCss.Should().Contain("flex-wrap: nowrap");
        editorCss.Should().Contain("min-width: 40px");
    }

    [Test]
    public void OnChipClicked_Only_Selects_Or_Deselects()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        var chipClicked = page.Split("private void OnChipClicked", 2)[1]
            .Split("private PassingEditorCell SelectedPassingCell", 2)[0];

        chipClicked.Should().Contain("ToggleCellSelection");
        chipClicked.Should().Contain("SelectCell");
        chipClicked.Should().Contain("_direct.HasSelection");
        chipClicked.Should().NotContain("ApplyChipDrop");
        chipClicked.Should().NotContain("SetLandingTarget");
        chipClicked.Should().NotContain("CycleTarget");
    }

    [Test]
    public void PassingChipAccessibleName_Does_Not_Suggest_Landing_On_Click()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        var accessibleName = page.Split("private string PassingChipAccessibleName", 2)[1]
            .Split("private string LandingSlotStateClass", 2)[0];

        accessibleName.Should().Contain("Landing of selected throw from");
        accessibleName.Should().NotContain("Press to land");
    }

    [Test]
    public void Cells_Legend_Explains_Selection_States()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );

        page.Should().Contain("class=\"lab-chip-legend\"");
        page.Should().Contain("feeding-beat self");
        page.Should().Contain("is-selected");
        page.Should().Contain("is-landing");
        page.Should().Contain("is-incoming");
        page.Should().Contain("Incoming throw");
        page.Should().Contain("<PassingThrowChipRow");
        page.Should().NotContain("<button class=\"feeding-beat self\"");

        var legend = page.Split("class=\"lab-chip-legend\"", 2)[1].Split("</ul>", 2)[0];
        legend.Should().NotContain("Throw display");
        page.Should()
            .Contain(
                "<FeedingThrowDisplayModeToggle Mode=\"_throwDisplayMode\" ModeChanged=\"OnThrowDisplayModeChanged\" />"
            );
    }

    [Test]
    public void Selected_Throw_Shows_Incoming_Sources_In_Grid()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        var css = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "PassingThrowChipRow.razor.css")
        );
        var row = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "PassingThrowChipRow.razor")
        );

        page.Should().Contain("SourcesLandingAt(_direct.SelectedPerson, _direct.SelectedBeat)");
        page.Should().Contain("IsIncomingSourceForSelection");
        page.Should().NotContain("class=\"lab-incoming-throws\"");
        page.Should().NotContain("class=\"lab-selected-cell\"");
        page.Should().Contain("Landings=\"GetTableLandings()\"");

        css.Should().Contain(".feeding-beat.is-incoming");
        row.Should().Contain("is-unrelated");
        css.Should().Contain(".feeding-beat.is-unrelated");
    }

    [Test]
    public void Pass_Destinations_Can_Be_Toggled_And_Appear_On_Passes()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        var chipRow = ReadGeneratorSource(
            Path.Combine("Components", "Feeding", "FeedingThrowChipRow.razor")
        );
        var chipButton = ReadGeneratorSource(
            Path.Combine("Components", "Feeding", "FeedingThrowChipButton.razor")
        );
        var css = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "PassingPatternTable.razor.css")
        );

        page.Should().Contain("@L[\"Pass destinations\"]");
        page.Should().Contain("aria-pressed=\"@(_showPassDestinations ? \"true\" : \"false\")\"");
        page.Should().Contain("ShowPassDestinations=\"_showPassDestinations\"");
        page.Should()
            .Contain("cell.TargetPerson is int target ? _direct.People[target].Name : null");
        page.Should().Contain("settings.ShowPassDestinations = _showPassDestinations");
        chipRow.Should().Contain("ShowPassDestinations");
        chipButton.Should().Contain("ShowDestination && Chip.Kind == PassOrSelf.Pass");
        chipButton
            .Should()
            .Contain("class=\"feeding-beat-destination ")
            .And.Contain("\"is-hidden\"");
        css.Should().Contain(".lab-destination-toggle");
        css.Should().Contain("min-height: 44px");
    }

    [Test]
    public void Page_Is_Localized_And_Has_A_Mobile_Layout()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        var css = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor.css")
        );

        page.Should().Contain("IStringLocalizer<SiteswapLabPage>");
        css.Should().Contain("@media (max-width: 480px)");
        css.Should().Contain("min-height: 44px");
        css.Should().Contain(":focus-visible");
    }

    [Test]
    public void Large_Pattern_Derived_Data_Is_Cached_And_Visualizations_Are_Lazy()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );
        var derivedData = Regex
            .Match(
                page,
                "private void EnsureDerivedData\\(\\)(?<body>[\\s\\S]*?)private void EnsurePassingDiagram"
            )
            .Groups["body"]
            .Value;
        var landingDisplay = Regex
            .Match(
                page,
                "private string LandingSlotStateClass\\(int person, int beat\\)(?<body>[\\s\\S]*?)private string\\? LandingSlotStateName"
            )
            .Groups["body"]
            .Value;

        derivedData.Should().NotBeEmpty();
        derivedData.Should().NotContain("CreatePassingPattern");
        derivedData.Should().Contain("_cachedCollisionTargets = _direct.CollisionTargets");
        derivedData.Should().Contain("_cachedEmptyTargets = _direct.EmptyTargets");
        derivedData.Should().Contain("_direct.SourcesLandingAt");
        landingDisplay.Should().Contain("_cachedCollisionTargets.Contains(slot)");
        landingDisplay.Should().Contain("_cachedEmptyTargets.Contains(slot)");
        page.Should().Contain("if (_showPassingAnimation)");
        page.Should().Contain("if (_showCausalDiagram)");
        page.Should().Contain("EnsurePassingDiagram();");
    }

    [Test]
    public void Visualizations_Use_The_Same_Table_As_The_Editor()
    {
        var page = ReadGeneratorSource(
            Path.Combine("Components", "SiteswapLab", "SiteswapLabPage.razor")
        );

        page.Should().Contain("_cachedPassingTable = _direct.CaptureThrows()");
        page.Should().Contain("return CurrentPassingTable[person].Select");
        page.Should()
            .ContainAll(
                "var (heights, targets) = PassingTableValues(CurrentPassingTable)",
                "EnsurePassingDiagram();",
                "ExternalState="
            );
        Regex.Matches(page, @"PassingTableValues\(CurrentPassingTable\)").Should().HaveCount(2);
    }

    private static string ReadGeneratorSource(string relativePathUnderGeneratorProject) =>
        File.ReadAllText(
            Path.Combine(
                TestContext.CurrentContext.TestDirectory,
                "..",
                "..",
                "..",
                "..",
                "Siteswaps.Generator",
                relativePathUnderGeneratorProject
            )
        );
}
