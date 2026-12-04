using FluentAssertions;
using Microsoft.Playwright;
using NUnit.Framework;
using PlaywrightTesting.Infrastructure;
using Siteswaps.Design.Tests.Infrastructure;

namespace Siteswaps.Design.Tests;

/// <summary>Asserts Passing Zone CTA orange and cyan focus language on /wizard (mockup pz-btn-primary = orange).</summary>
[TestFixture]
[Category("Ui")]
public sealed class WizardCtaFocusTests
{
    /// <summary>Summary: Forward CTA (Weiter) must use brand orange #f9a500 with dark purple text, not purple fill or Bootstrap primary.</summary>
    [Test]
    public async Task Wizard_ForwardCta_UsesBrandOrangeNotPurpleFill()
    {
        await using var design = await WizardDesignPage.OpenAsync(
            SharedE2EHostFixture.Host.Fixture
        );
        var button = design.PrimaryForwardButton;
        await Assertions.Expect(button).ToBeVisibleAsync();

        var backgroundImage = await WizardDesignPage.StyleAsync(button, "background-image");
        var backgroundColor = await WizardDesignPage.StyleAsync(button, "background-color");
        var color = await WizardDesignPage.StyleAsync(button, "color");
        var combinedBg = $"{backgroundImage} {backgroundColor}";

        (
            DesignColor.CssContainsHex(combinedBg, DesignColor.BrandOrange)
            || DesignColor.EqualsHex(backgroundColor, DesignColor.BrandOrange)
        )
            .Should()
            .BeTrue(
                $"Weiter CTA must use brand orange {DesignColor.BrandOrange}, got bg={combinedBg}"
            );

        DesignColor
            .EqualsHex(backgroundColor, DesignColor.BrandPurple700)
            .Should()
            .BeFalse("Weiter must not be flat purple-700; mockup pz-btn-primary is orange");

        DesignColor
            .EqualsHex(color, DesignColor.BrandPurple950)
            .Should()
            .BeTrue(
                $"orange CTA text must be dark purple {DesignColor.BrandPurple950}, got {color}"
            );

        DesignColor.CssContainsHex(combinedBg, DesignColor.LegacyMaterialPurple).Should().BeFalse();
    }

    /// <summary>Summary: Generate CTA must use orange gradient #f9a500 with purple-950 text for contrast.</summary>
    [Test]
    public async Task Wizard_GenerateCta_UsesOrangeGradientWithDarkPurpleText()
    {
        await using var design = await WizardDesignPage.OpenAsync(
            SharedE2EHostFixture.Host.Fixture
        );
        await design.Wizard.ClickNextAsync();
        await design.Wizard.ClickNextAsync();
        await Assertions.Expect(design.GenerateButton).ToBeVisibleAsync();

        var backgroundImage = await WizardDesignPage.StyleAsync(
            design.GenerateButton,
            "background-image"
        );
        var backgroundColor = await WizardDesignPage.StyleAsync(
            design.GenerateButton,
            "background-color"
        );
        var color = await WizardDesignPage.StyleAsync(design.GenerateButton, "color");
        var combinedBg = $"{backgroundImage} {backgroundColor}";

        DesignColor
            .CssContainsHex(combinedBg, DesignColor.BrandOrange)
            .Should()
            .BeTrue(
                $"Generate CTA must include orange {DesignColor.BrandOrange}, got {combinedBg}"
            );

        DesignColor
            .EqualsHex(color, DesignColor.BrandPurple950)
            .Should()
            .BeTrue(
                $"Generate CTA text must be {DesignColor.BrandPurple950} for contrast, got {color}"
            );
    }

    /// <summary>Summary: Keyboard focus ring on wizard controls must be cyan #00b3ff, not browser default or Material blue.</summary>
    [Test]
    public async Task Wizard_FocusVisible_UsesBrandCyanOutline()
    {
        await using var design = await WizardDesignPage.OpenAsync(
            SharedE2EHostFixture.Host.Fixture
        );
        var button = design.PrimaryForwardButton;
        await WizardDesignPage.FocusVisibleAsync(button);

        var outlineColor = await WizardDesignPage.StyleAsync(button, "outline-color");
        var outlineStyle = await WizardDesignPage.StyleAsync(button, "outline-style");
        var outlineWidth = DesignColor.ParseCssPx(
            await WizardDesignPage.StyleAsync(button, "outline-width")
        );

        outlineStyle.Should().NotBe("none");
        outlineWidth.Should().BeGreaterThanOrEqualTo(2);
        DesignColor
            .EqualsHex(outlineColor, DesignColor.BrandCyan)
            .Should()
            .BeTrue($"focus outline must be cyan {DesignColor.BrandCyan}, got {outlineColor}");
    }

    /// <summary>Summary: Ghost Back control stays soft lavender purple-100, not gray Bootstrap secondary.</summary>
    [Test]
    public async Task Wizard_GhostBack_UsesLavenderPurpleNotGray()
    {
        await using var design = await WizardDesignPage.OpenAsync(
            SharedE2EHostFixture.Host.Fixture
        );
        await design.Wizard.ClickNextAsync();
        await Assertions.Expect(design.GhostBackButton).ToBeVisibleAsync();

        var background = await WizardDesignPage.StyleAsync(
            design.GhostBackButton,
            "background-color"
        );
        var color = await WizardDesignPage.StyleAsync(design.GhostBackButton, "color");

        DesignColor
            .EqualsHex(background, DesignColor.BrandPurple100)
            .Should()
            .BeTrue($"ghost back bg must be {DesignColor.BrandPurple100}, got {background}");
        DesignColor
            .EqualsHex(color, DesignColor.BrandPurple700)
            .Should()
            .BeTrue($"ghost back text must be {DesignColor.BrandPurple700}, got {color}");
    }
}
