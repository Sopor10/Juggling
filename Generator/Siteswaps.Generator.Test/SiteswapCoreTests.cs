using FluentAssertions;
using Siteswaps.Generator.Core.Generator;

namespace Siteswaps.Generator.Test;

public class SiteswapCoreTests
{
    [Test]
    public void String_Notation_Parses_Extended_Heights()
    {
        Siteswap.CreateFromCorrect("a74").Items.Should().Equal(10, 7, 4);
    }

    [Test]
    public void String_Notation_Renders_Extended_Heights()
    {
        Siteswap.CreateFromCorrect("a74").ToString().Should().Be("a74");
    }

    [Test]
    public void String_Notation_Exposes_The_Period()
    {
        Siteswap.CreateFromCorrect("a74").Period.Value.Should().Be(3);
    }

    [Test]
    public void Generated_Siteswap_Copies_Source_Items()
    {
        var source = new[] { 5, 3, 1 };

        var siteswap = Siteswap.CreateFromGenerated(source);
        source[0] = 0;

        siteswap.Items.Should().Equal(5, 3, 1);
    }

    [Test]
    public void Siteswaps_With_The_Same_Notation_Are_Equal()
    {
        var first = Siteswap.CreateFromCorrect(10, 7, 4);
        var same = Siteswap.CreateFromCorrect("a74");

        first.Equals(same).Should().BeTrue();
    }

    [Test]
    public void Siteswaps_With_Different_Notation_Are_Not_Equal()
    {
        var first = Siteswap.CreateFromCorrect(10, 7, 2);
        var different = Siteswap.CreateFromCorrect(10, 7, 3);

        first.Equals(different).Should().BeFalse();
    }

    [Test]
    public void Siteswap_Is_Not_Equal_To_Null()
    {
        Siteswap.CreateFromCorrect(10, 7, 2).Equals((Siteswap?)null).Should().BeFalse();
    }

    [Test]
    public void Siteswap_Exposes_The_Average()
    {
        Siteswap.CreateFromCorrect(5, 3, 1).Average.Should().BeApproximately(3, 0.001);
    }

    [Test]
    public void Siteswap_Recognizes_A_Valid_Siteswap()
    {
        Siteswap.CreateFromCorrect(5, 3, 1).IsValid().Should().BeTrue();
    }

    [Test]
    public void Siteswap_Rejects_Duplicate_Landing_Positions()
    {
        Siteswap.CreateFromCorrect(3, 2).IsValid().Should().BeFalse();
    }

    [Test]
    public void Siteswap_Rejects_Landing_Positions_That_Only_Collide_After_Modulo()
    {
        Siteswap.CreateFromCorrect(1, 3, 0).IsValid().Should().BeFalse();
    }

    [Test]
    public void Siteswap_IsValid_Preserves_Landing_Set_Semantics_For_Edge_Cases()
    {
        int[][] cases =
        [
            [],
            [-1, 0],
            [0, -1, 0],
            [1, 3, 0],
            Enumerable.Repeat(1, Siteswap.MaxPeriodLength).ToArray(),
            Enumerable.Repeat(1, Siteswap.MaxPeriodLength + 1).ToArray(),
        ];

        foreach (var items in cases)
        {
            var expected =
                items.Select((height, index) => (height + index) % items.Length)
                    .ToHashSet()
                    .Count == items.Length;
            Siteswap.CreateFromCorrect(items).IsValid().Should().Be(expected);
        }
    }

    [Test]
    public void LocalSiteswap_Exposes_Global_Notation()
    {
        var local = Siteswap.CreateFromCorrect(5, 3, 1).GetLocalSiteswap(0, 2);

        local.GlobalNotation.Should().Be("513");
    }

    [Test]
    public void LocalSiteswap_Exposes_Local_Notation()
    {
        var local = Siteswap.CreateFromCorrect(5, 3, 1).GetLocalSiteswap(0, 2);

        local.LocalNotation.Should().Be("2.5 0.5 1.5");
    }

    [Test]
    public void LocalSiteswap_Exposes_The_Average()
    {
        Siteswap
            .CreateFromCorrect(5, 3, 1)
            .GetLocalSiteswap(0, 2)
            .Average()
            .Should()
            .BeApproximately(1.5, 0.001);
    }

    [Test]
    public void LocalSiteswap_Rejects_An_Invalid_Global_Siteswap()
    {
        Siteswap
            .CreateFromCorrect(5, 3, 1)
            .GetLocalSiteswap(0, 2)
            .IsValidAsGlobalSiteswap()
            .Should()
            .BeFalse();
    }

    [Test]
    public void LocalSiteswap_Recognizes_A_Valid_Global_Siteswap()
    {
        Siteswap
            .CreateFromCorrect(5, 3, 1)
            .GetLocalSiteswap(0, 1)
            .IsValidAsGlobalSiteswap()
            .Should()
            .BeTrue();
    }
}
