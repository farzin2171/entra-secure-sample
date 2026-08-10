using EntraSample.Events.Client;
using EntraSample.Events.Contracts;
using EntraSample.Events.Web.Models;
using FluentAssertions;

namespace EntraSample.Events.Web.UnitTests.Models;

/// <summary>
/// FR-105: the address bar is the single source of truth for the catalogue view. Parsing is
/// forgiving (bad input normalises, never errors) and emitting is clean (defaults omitted),
/// and the two compose losslessly so a shared address always reproduces the view.
/// </summary>
public class CatalogueQueryParserTests
{
    [Fact]
    public void Parse_NoInput_AppliesDefaults()
    {
        var query = CatalogueQueryParser.Parse(null, null, null, null);

        query.Status.Should().BeNull();
        query.Search.Should().BeNull();
        query.Page.Should().Be(1);
        query.PageSize.Should().Be(20);
    }

    [Theory]
    [InlineData("draft", EventProgramStatusDto.Draft)]
    [InlineData("PUBLISHED", EventProgramStatusDto.Published)]
    [InlineData("Cancelled", EventProgramStatusDto.Cancelled)]
    public void Parse_RecognisedStatus_IsCaseInsensitive(string input, EventProgramStatusDto expected)
    {
        CatalogueQueryParser.Parse(input, null, null, null).Status.Should().Be(expected);
    }

    [Theory]
    [InlineData("banana")]
    [InlineData("")]
    [InlineData("42")]
    public void Parse_UnrecognisedStatus_BecomesNullNotAnError(string input)
    {
        CatalogueQueryParser.Parse(input, null, null, null).Status.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-3)]
    public void Parse_PageBelowOne_BecomesOne(int? page)
    {
        CatalogueQueryParser.Parse(null, null, page, null).Page.Should().Be(1);
    }

    [Fact]
    public void Parse_WhitespaceSearch_BecomesNull()
    {
        CatalogueQueryParser.Parse(null, "   ", null, null).Search.Should().BeNull();
    }

    [Fact]
    public void Parse_SearchIsTrimmed()
    {
        CatalogueQueryParser.Parse(null, "  tech days  ", null, null).Search.Should().Be("tech days");
    }

    [Fact]
    public void Parse_SharedAddressPageSize_IsHonoured()
    {
        CatalogueQueryParser.Parse(null, null, null, 3).PageSize.Should().Be(3);
    }

    [Fact]
    public void ToRouteValues_Defaults_EmitNothing()
    {
        CatalogueQueryParser.ToRouteValues(new CatalogueQuery()).Should().BeEmpty();
    }

    [Fact]
    public void ToRouteValues_FullQuery_EmitsEveryNonDefault()
    {
        var query = new CatalogueQuery
        {
            Status = EventProgramStatusDto.Published,
            Search = "tech",
            Page = 3,
            PageSize = 10,
        };

        var values = CatalogueQueryParser.ToRouteValues(query);

        values.Should().Equal(new Dictionary<string, string?>
        {
            ["status"] = "published",
            ["search"] = "tech",
            ["page"] = "3",
            ["pageSize"] = "10",
        });
    }

    [Fact]
    public void ToRouteValues_PageOverride_TargetsThatPageKeepingTheRestOfTheView()
    {
        var query = new CatalogueQuery { Status = EventProgramStatusDto.Draft, Page = 5 };

        var values = CatalogueQueryParser.ToRouteValues(query, page: 2);

        values["page"].Should().Be("2");
        values["status"].Should().Be("draft");
    }

    [Theory]
    [InlineData(null, null, 1, 20)]
    [InlineData("published", "tech days", 3, 10)]
    [InlineData("draft", null, 2, 20)]
    [InlineData(null, "montreal", 1, 3)]
    public void RoundTrip_EmitThenParse_IsLossless(
        string? status, string? search, int page, int pageSize)
    {
        var original = CatalogueQueryParser.Parse(status, search, page, pageSize);

        var emitted = CatalogueQueryParser.ToRouteValues(original);
        var reparsed = CatalogueQueryParser.Parse(
            emitted.GetValueOrDefault("status"),
            emitted.GetValueOrDefault("search"),
            emitted.TryGetValue("page", out var p) ? int.Parse(p!) : null,
            emitted.TryGetValue("pageSize", out var ps) ? int.Parse(ps!) : null);

        reparsed.Should().Be(original, "a shared or bookmarked address must reproduce the view (FR-105)");
    }
}
