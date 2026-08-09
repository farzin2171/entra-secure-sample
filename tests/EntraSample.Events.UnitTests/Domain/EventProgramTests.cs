using EntraSample.Events.Domain.Entities;
using EntraSample.Events.Domain.Enums;
using EntraSample.Events.Domain.Exceptions;
using FluentAssertions;

namespace EntraSample.Events.UnitTests.Domain;

public class EventProgramTests
{
    private static readonly DateTimeOffset FutureStart = DateTimeOffset.UtcNow.AddDays(30);
    private static readonly DateTimeOffset FutureEnd = FutureStart.AddHours(4);

    private static EventProgram CreateValid() => EventProgram.Create(
        "Architecture Deep Dive",
        "A hands-on walkthrough of the four-layer sample.",
        "Montreal HQ, Room 4B",
        40,
        FutureStart,
        FutureEnd);

    // --- Creation (FR-001..FR-004) ---

    [Fact]
    public void Create_WithValidDetails_ReturnsDraftWithIdentityAndTimestamps()
    {
        var program = CreateValid();

        program.Id.Should().NotBeEmpty();
        program.Status.Should().Be(EventProgramStatus.Draft);
        program.CreatedAt.Should().Be(program.UpdatedAt);
        program.Title.Should().Be("Architecture Deep Dive");
        program.Capacity.Should().Be(40);
    }

    // --- Creation validation (FR-014, FR-015, FR-016) ---

    [Fact]
    public void Create_WithEndNotStrictlyAfterStart_ThrowsNamingBothDateFields()
    {
        var act = () => EventProgram.Create("T", null, "L", 10, FutureStart, FutureStart);

        act.Should().Throw<DomainException>()
            .Which.Errors.Keys.Should().Contain([nameof(EventProgram.StartsAt), nameof(EventProgram.EndsAt)]);
    }

    [Fact]
    public void Create_WithStartInThePast_ThrowsNamingStartsAt()
    {
        var pastStart = DateTimeOffset.UtcNow.AddDays(-1);

        var act = () => EventProgram.Create("T", null, "L", 10, pastStart, pastStart.AddHours(2));

        act.Should().Throw<DomainException>()
            .Which.Errors.Keys.Should().Contain(nameof(EventProgram.StartsAt));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankTitle_ThrowsNamingTitle(string title)
    {
        var act = () => EventProgram.Create(title, null, "L", 10, FutureStart, FutureEnd);

        act.Should().Throw<DomainException>()
            .Which.Errors.Keys.Should().Contain(nameof(EventProgram.Title));
    }

    [Fact]
    public void Create_WithTitleOver200Characters_ThrowsNamingTitle()
    {
        var act = () => EventProgram.Create(new string('x', 201), null, "L", 10, FutureStart, FutureEnd);

        act.Should().Throw<DomainException>()
            .Which.Errors.Keys.Should().Contain(nameof(EventProgram.Title));
    }

    [Fact]
    public void Create_WithDescriptionOver2000Characters_ThrowsNamingDescription()
    {
        var act = () => EventProgram.Create("T", new string('x', 2001), "L", 10, FutureStart, FutureEnd);

        act.Should().Throw<DomainException>()
            .Which.Errors.Keys.Should().Contain(nameof(EventProgram.Description));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankLocation_ThrowsNamingLocation(string location)
    {
        var act = () => EventProgram.Create("T", null, location, 10, FutureStart, FutureEnd);

        act.Should().Throw<DomainException>()
            .Which.Errors.Keys.Should().Contain(nameof(EventProgram.Location));
    }

    [Fact]
    public void Create_WithLocationOver200Characters_ThrowsNamingLocation()
    {
        var act = () => EventProgram.Create("T", null, new string('x', 201), 10, FutureStart, FutureEnd);

        act.Should().Throw<DomainException>()
            .Which.Errors.Keys.Should().Contain(nameof(EventProgram.Location));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100001)]
    public void Create_WithCapacityOutOfRange_ThrowsNamingCapacity(int capacity)
    {
        var act = () => EventProgram.Create("T", null, "L", capacity, FutureStart, FutureEnd);

        act.Should().Throw<DomainException>()
            .Which.Errors.Keys.Should().Contain(nameof(EventProgram.Capacity));
    }

    [Fact]
    public void Create_WithSeveralInvalidFields_NamesEveryOffendingField()
    {
        var act = () => EventProgram.Create("", null, "", 0, FutureStart, FutureStart);

        act.Should().Throw<DomainException>()
            .Which.Errors.Keys.Should().Contain([
                nameof(EventProgram.Title),
                nameof(EventProgram.Location),
                nameof(EventProgram.Capacity),
                nameof(EventProgram.EndsAt),
            ]);
    }

    // --- Updating (FR-009, FR-004) ---

    [Fact]
    public void UpdateDetails_OnDraft_PersistsChangesAndAdvancesUpdatedAt()
    {
        var program = CreateValid();
        var createdAt = program.CreatedAt;
        Thread.Sleep(15);

        program.UpdateDetails("New title", "New description", "New venue", 80, FutureStart, FutureEnd);

        program.Title.Should().Be("New title");
        program.Capacity.Should().Be(80);
        program.CreatedAt.Should().Be(createdAt);
        program.UpdatedAt.Should().BeAfter(createdAt);
    }

    [Fact]
    public void UpdateDetails_AllowsAStartDateInThePast()
    {
        var program = CreateValid();
        var pastStart = DateTimeOffset.UtcNow.AddDays(-1);

        var act = () => program.UpdateDetails("T", null, "L", 10, pastStart, pastStart.AddHours(2));

        act.Should().NotThrow("FR-015 applies at creation only — an in-flight program stays editable");
    }

    [Fact]
    public void UpdateDetails_WithInvalidFields_ThrowsNamingThem()
    {
        var program = CreateValid();

        var act = () => program.UpdateDetails("", null, "L", 10, FutureStart, FutureEnd);

        act.Should().Throw<DomainException>()
            .Which.Errors.Keys.Should().Contain(nameof(EventProgram.Title));
    }

    [Fact]
    public void UpdateDetails_OnCancelledProgram_ThrowsConflict()
    {
        var program = CreateValid();
        program.Cancel();

        var act = () => program.UpdateDetails("T", null, "L", 10, FutureStart, FutureEnd);

        act.Should().Throw<ConflictException>();
    }

    // --- Lifecycle transitions (FR-010, FR-011, FR-012) ---

    [Fact]
    public void Publish_OnDraft_BecomesPublished()
    {
        var program = CreateValid();

        program.Publish();

        program.Status.Should().Be(EventProgramStatus.Published);
    }

    [Fact]
    public void Publish_OnPublishedProgram_ThrowsConflict()
    {
        var program = CreateValid();
        program.Publish();

        var act = program.Publish;

        act.Should().Throw<ConflictException>();
    }

    [Fact]
    public void Publish_OnCancelledProgram_ThrowsConflict()
    {
        var program = CreateValid();
        program.Cancel();

        var act = program.Publish;

        act.Should().Throw<ConflictException>();
    }

    [Fact]
    public void Cancel_OnDraft_BecomesCancelled()
    {
        var program = CreateValid();

        program.Cancel();

        program.Status.Should().Be(EventProgramStatus.Cancelled);
    }

    [Fact]
    public void Cancel_OnPublishedProgram_BecomesCancelled()
    {
        var program = CreateValid();
        program.Publish();

        program.Cancel();

        program.Status.Should().Be(EventProgramStatus.Cancelled);
    }

    [Fact]
    public void Cancel_OnCancelledProgram_ThrowsConflict()
    {
        var program = CreateValid();
        program.Cancel();

        var act = program.Cancel;

        act.Should().Throw<ConflictException>();
    }
}
