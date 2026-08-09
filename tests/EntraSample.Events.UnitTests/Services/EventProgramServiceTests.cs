using EntraSample.Events.Data.Repositories.Interfaces;
using EntraSample.Events.Domain.Entities;
using EntraSample.Events.Domain.Enums;
using EntraSample.Events.Domain.Exceptions;
using EntraSample.Events.Services;
using EntraSample.Events.Services.Authorization;
using FluentAssertions;
using NSubstitute;

namespace EntraSample.Events.UnitTests.Services;

public class EventProgramServiceTests
{
    private readonly IEventProgramRepository _repository = Substitute.For<IEventProgramRepository>();
    private readonly IEventProgramAuthorizationContext _authorizationContext =
        Substitute.For<IEventProgramAuthorizationContext>();
    private readonly EventProgramService _service;

    public EventProgramServiceTests()
    {
        _authorizationContext.CanEdit.Returns(true);
        _authorizationContext.CanPublish.Returns(true);
        _authorizationContext.CanDelete.Returns(true);
        _service = new EventProgramService(_repository, _authorizationContext);
    }

    private static EventProgram CreateProgram() => EventProgram.Create(
        "Architecture Deep Dive",
        "A hands-on walkthrough.",
        "Montreal HQ",
        40,
        DateTimeOffset.UtcNow.AddDays(30),
        DateTimeOffset.UtcNow.AddDays(30).AddHours(4));

    // --- GetByIdAsync ---

    [Fact]
    public async Task GetByIdAsync_UnknownId_ThrowsNotFound()
    {
        _repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((EventProgram?)null);

        var act = () => _service.GetByIdAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GetByIdAsync_ExistingProgram_ReturnsIt()
    {
        var program = CreateProgram();
        _repository.GetByIdAsync(program.Id, Arg.Any<CancellationToken>()).Returns(program);

        var result = await _service.GetByIdAsync(program.Id);

        result.Should().BeSameAs(program);
    }

    // --- CreateAsync ---

    [Fact]
    public async Task CreateAsync_WhenEditingIsDenied_ThrowsForbiddenWithoutTouchingTheRepository()
    {
        _authorizationContext.CanEdit.Returns(false);

        var act = () => _service.CreateAsync(
            "T", null, "L", 10, DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2));

        await act.Should().ThrowAsync<ForbiddenException>();
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task CreateAsync_WithValidDetails_PersistsAndReturnsTheDraft()
    {
        _repository.AddAsync(Arg.Any<EventProgram>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<EventProgram>());
        var startsAt = DateTimeOffset.UtcNow.AddDays(30);

        var result = await _service.CreateAsync("T", "D", "L", 10, startsAt, startsAt.AddHours(2));

        result.Title.Should().Be("T");
        result.StartsAt.Should().Be(startsAt);
        await _repository.Received(1).AddAsync(result, Arg.Any<CancellationToken>());
    }

    // --- UpdateAsync ---

    [Fact]
    public async Task UpdateAsync_UnknownId_ThrowsNotFoundWithoutPersisting()
    {
        _repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((EventProgram?)null);

        var act = () => _service.UpdateAsync(
            Guid.NewGuid(), "T", null, "L", 10,
            DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2));

        await act.Should().ThrowAsync<NotFoundException>();
        await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Fact]
    public async Task UpdateAsync_CancelledProgram_ThrowsConflictWithoutPersisting()
    {
        var program = CreateProgram();
        program.Cancel();
        _repository.GetByIdAsync(program.Id, Arg.Any<CancellationToken>()).Returns(program);

        var act = () => _service.UpdateAsync(
            program.Id, "T", null, "L", 10,
            DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2));

        await act.Should().ThrowAsync<ConflictException>();
        await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Fact]
    public async Task UpdateAsync_WhenEditingIsDenied_ThrowsForbiddenWithoutTouchingTheRepository()
    {
        _authorizationContext.CanEdit.Returns(false);

        var act = () => _service.UpdateAsync(
            Guid.NewGuid(), "T", null, "L", 10,
            DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2));

        await act.Should().ThrowAsync<ForbiddenException>();
        await _repository.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
        await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Fact]
    public async Task UpdateAsync_WithValidDetails_AppliesThemAndPersists()
    {
        var program = CreateProgram();
        _repository.GetByIdAsync(program.Id, Arg.Any<CancellationToken>()).Returns(program);
        var newStarts = DateTimeOffset.UtcNow.AddDays(60);

        await _service.UpdateAsync(
            program.Id, "Renamed", "New description.", "Quebec City", 75, newStarts, newStarts.AddHours(2));

        program.Title.Should().Be("Renamed");
        program.Capacity.Should().Be(75);
        await _repository.Received(1).UpdateAsync(program, Arg.Any<CancellationToken>());
    }

    // --- PublishAsync ---

    [Fact]
    public async Task PublishAsync_WhenPublishingIsDenied_ThrowsForbiddenWithoutTouchingTheRepository()
    {
        _authorizationContext.CanPublish.Returns(false);

        var act = () => _service.PublishAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<ForbiddenException>();
        await _repository.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
        await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Fact]
    public async Task PublishAsync_UnknownId_ThrowsNotFound()
    {
        _repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((EventProgram?)null);

        var act = () => _service.PublishAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task PublishAsync_NonDraftProgram_ThrowsConflictWithoutPersisting()
    {
        var program = CreateProgram();
        program.Publish();
        _repository.GetByIdAsync(program.Id, Arg.Any<CancellationToken>()).Returns(program);

        var act = () => _service.PublishAsync(program.Id);

        await act.Should().ThrowAsync<ConflictException>();
        await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Fact]
    public async Task PublishAsync_Draft_PublishesAndPersists()
    {
        var program = CreateProgram();
        _repository.GetByIdAsync(program.Id, Arg.Any<CancellationToken>()).Returns(program);

        await _service.PublishAsync(program.Id);

        program.Status.Should().Be(EventProgramStatus.Published);
        await _repository.Received(1).UpdateAsync(program, Arg.Any<CancellationToken>());
    }

    // --- CancelAsync ---

    [Fact]
    public async Task CancelAsync_WhenEditingIsDenied_ThrowsForbiddenWithoutTouchingTheRepository()
    {
        _authorizationContext.CanEdit.Returns(false);

        var act = () => _service.CancelAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<ForbiddenException>();
        await _repository.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
        await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Fact]
    public async Task CancelAsync_UnknownId_ThrowsNotFound()
    {
        _repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((EventProgram?)null);

        var act = () => _service.CancelAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CancelAsync_AlreadyCancelledProgram_ThrowsConflictWithoutPersisting()
    {
        var program = CreateProgram();
        program.Cancel();
        _repository.GetByIdAsync(program.Id, Arg.Any<CancellationToken>()).Returns(program);

        var act = () => _service.CancelAsync(program.Id);

        await act.Should().ThrowAsync<ConflictException>();
        await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Fact]
    public async Task CancelAsync_PublishedProgram_CancelsAndPersists()
    {
        var program = CreateProgram();
        program.Publish();
        _repository.GetByIdAsync(program.Id, Arg.Any<CancellationToken>()).Returns(program);

        await _service.CancelAsync(program.Id);

        program.Status.Should().Be(EventProgramStatus.Cancelled);
        await _repository.Received(1).UpdateAsync(program, Arg.Any<CancellationToken>());
    }

    // --- SearchAsync ---

    [Fact]
    public async Task SearchAsync_ClampsPageAndPageSizeToSafeBounds()
    {
        _repository.SearchAsync(
                Arg.Any<EventProgramStatus?>(), Arg.Any<string?>(),
                Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<EventProgram>)[], 0));

        await _service.SearchAsync(status: null, search: null, page: 0, pageSize: 500);

        await _repository.Received(1).SearchAsync(null, null, 1, 100, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SearchAsync_ReturnsPagingMetadataWithTotalPagesRoundedUp()
    {
        var programs = new[] { CreateProgram(), CreateProgram() };
        _repository.SearchAsync(null, null, 2, 2, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<EventProgram>)programs, 7));

        var result = await _service.SearchAsync(status: null, search: null, page: 2, pageSize: 2);

        result.Items.Should().HaveCount(2);
        result.Page.Should().Be(2);
        result.PageSize.Should().Be(2);
        result.TotalCount.Should().Be(7);
        result.TotalPages.Should().Be(4);
    }

    [Fact]
    public async Task SearchAsync_PassesStatusAndSearchThroughToTheRepository()
    {
        _repository.SearchAsync(
                Arg.Any<EventProgramStatus?>(), Arg.Any<string?>(),
                Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<EventProgram>)[], 0));

        await _service.SearchAsync(EventProgramStatus.Published, "summit", page: 1, pageSize: 20);

        await _repository.Received(1).SearchAsync(
            EventProgramStatus.Published, "summit", 1, 20, Arg.Any<CancellationToken>());
    }

    // --- DeleteAsync ---

    [Fact]
    public async Task DeleteAsync_WhenDeletingIsDenied_ThrowsForbiddenWithoutTouchingTheRepository()
    {
        _authorizationContext.CanDelete.Returns(false);

        var act = () => _service.DeleteAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<ForbiddenException>();
        await _repository.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
        await _repository.DidNotReceiveWithAnyArgs().DeleteAsync(default!, default);
    }

    [Fact]
    public async Task DeleteAsync_UnknownId_ThrowsNotFoundWithoutDeleting()
    {
        _repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((EventProgram?)null);

        var act = () => _service.DeleteAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<NotFoundException>();
        await _repository.DidNotReceiveWithAnyArgs().DeleteAsync(default!, default);
    }

    [Fact]
    public async Task DeleteAsync_ExistingProgram_DeletesItPermanently()
    {
        var program = CreateProgram();
        program.Cancel();
        _repository.GetByIdAsync(program.Id, Arg.Any<CancellationToken>()).Returns(program);

        await _service.DeleteAsync(program.Id);

        await _repository.Received(1).DeleteAsync(program, Arg.Any<CancellationToken>());
    }
}
