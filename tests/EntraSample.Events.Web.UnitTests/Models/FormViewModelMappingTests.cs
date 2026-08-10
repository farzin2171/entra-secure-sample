using System.Reflection;
using EntraSample.Events.Contracts;
using EntraSample.Events.Web.Models;
using FluentAssertions;

namespace EntraSample.Events.Web.UnitTests.Models;

/// <summary>
/// Guards the name alignment between <see cref="EventProgramFormViewModel"/> and the request
/// DTOs, in both directions (plan, Validation strategy). The API's 400 errors dictionary is
/// keyed by DTO property name and copied into ModelState verbatim (FR-112) — a silent mismatch
/// here is a validation message that renders nowhere, which is exactly the bug these tests
/// make loud.
/// </summary>
public class FormViewModelMappingTests
{
    private static string[] PropertyNames(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(property => property.Name)
            .ToArray();

    [Fact]
    public void FormViewModel_CoversEveryCreateRequestProperty()
    {
        PropertyNames(typeof(EventProgramFormViewModel))
            .Should().Contain(
                PropertyNames(typeof(CreateEventProgramRequest)),
                "every create-request field must have a same-named form field, or its API error would render nowhere");
    }

    [Fact]
    public void FormViewModel_CoversEveryUpdateRequestProperty()
    {
        PropertyNames(typeof(EventProgramFormViewModel))
            .Should().Contain(
                PropertyNames(typeof(UpdateEventProgramRequest)),
                "the editor is shared by create and edit (FR-108)");
    }

    [Fact]
    public void FormViewModel_HasNoPropertyOutsideTheRequests()
    {
        var requestNames = PropertyNames(typeof(CreateEventProgramRequest))
            .Union(PropertyNames(typeof(UpdateEventProgramRequest)));

        PropertyNames(typeof(EventProgramFormViewModel))
            .Should().BeSubsetOf(
                requestNames,
                "a form field with no DTO twin would silently never reach the API");
    }

    [Fact]
    public void ToCreateRequest_CopiesEveryFieldVerbatim()
    {
        var form = new EventProgramFormViewModel
        {
            Title = "Autumn Tech Days",
            Description = "Two days of talks.",
            Location = "Montreal",
            Capacity = 250,
            StartsAt = new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero),
            EndsAt = new DateTimeOffset(2026, 10, 2, 17, 0, 0, TimeSpan.Zero),
        };

        var request = form.ToCreateRequest();

        request.Should().Be(new CreateEventProgramRequest(
            "Autumn Tech Days",
            "Two days of talks.",
            "Montreal",
            250,
            new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 10, 2, 17, 0, 0, TimeSpan.Zero)));
    }
}
