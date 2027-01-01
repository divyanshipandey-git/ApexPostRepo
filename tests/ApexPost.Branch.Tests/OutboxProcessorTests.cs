using System.Net;
using ApexPost.Branch.Services.Sync;

namespace ApexPost.Branch.Tests;

public sealed class OutboxProcessorTests
{
    private sealed class FakeStore : IOutboxStore
    {
        public List<OutboxEntry> Entries { get; } = [];

        public IReadOnlyList<OutboxEntry> PendingOldestFirst() =>
            Entries.Where(e => e.State == OutboxState.Pending).OrderBy(e => e.CreatedAtUtc).ToList();

        public void Save(OutboxEntry entry)
        {
            Entries.RemoveAll(e => e.Id == entry.Id);
            Entries.Add(entry);
        }

        public void Remove(string id) => Entries.RemoveAll(e => e.Id == id);
    }

    private sealed class FakeTransport(Func<OutboxRequest, OutboxResponse> answer) : IOutboxTransport
    {
        public List<OutboxRequest> Sent { get; } = [];

        public int MaxParallel { get; private set; }

        private int _active;

        public async Task<OutboxResponse> SendAsync(OutboxRequest request, CancellationToken cancellationToken)
        {
            MaxParallel = Math.Max(MaxParallel, Interlocked.Increment(ref _active));
            await Task.Delay(20, cancellationToken);
            Interlocked.Decrement(ref _active);
            Sent.Add(request);
            return answer(request);
        }
    }

    private sealed class ManualClock(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static readonly DateTimeOffset T0 = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);

    private static OutboxEntry Entry(int minute, OutboxOperation op = OutboxOperation.SaveIntake, string tracking = "APX-20260101") => new()
    {
        Operation = op,
        TrackingNumber = tracking,
        PayloadJson = "{}",
        CreatedAtUtc = T0.AddMinutes(minute),
        RequestedStatus = "PickedUp",
    };

    private static OutboxResponse Reply(HttpStatusCode code, string body = "") => new(code, body);

    [Fact]
    public async Task SendsOldestFirst_AndRemovesWhatWasSent()
    {
        var store = new FakeStore();
        var newer = Entry(5);
        var older = Entry(1);
        store.Entries.AddRange([newer, older]);
        var transport = new FakeTransport(_ => Reply(HttpStatusCode.Created));
        var sentCount = 0;
        var processor = new OutboxProcessor(store, transport, new ManualClock(T0.AddHours(1)));
        processor.EntriesSent += n => sentCount = n;

        var result = await processor.RunAsync();

        Assert.Equal([older.Id, newer.Id], transport.Sent.Select(r => r.IdempotencyKey));
        Assert.Empty(store.Entries);
        Assert.Equal(2, sentCount);
        Assert.Equal(OutboxRunStatus.Done, result.Status);
    }

    [Fact]
    public async Task TwoRunsAtTheSameTime_NeverSendTwoRequestsAtOnce()
    {
        var store = new FakeStore();
        store.Entries.AddRange([Entry(1), Entry(2), Entry(3)]);
        var transport = new FakeTransport(_ => Reply(HttpStatusCode.Created));
        var processor = new OutboxProcessor(store, transport, new ManualClock(T0.AddHours(1)));

        var results = await Task.WhenAll(processor.RunAsync(), processor.RunAsync());

        Assert.Equal(1, transport.MaxParallel);
        Assert.Contains(results, r => r.Status == OutboxRunStatus.AlreadyRunning);
        Assert.Equal(3, transport.Sent.Count);
    }

    [Fact]
    public async Task IdempotencyKeyIsTheEntryId_AndStaysTheSameOnRetry()
    {
        var store = new FakeStore();
        var entry = Entry(1);
        store.Entries.Add(entry);
        var calls = 0;
        var transport = new FakeTransport(_ => ++calls == 1 ? Reply(HttpStatusCode.ServiceUnavailable) : Reply(HttpStatusCode.Created));
        var clock = new ManualClock(T0.AddHours(1));
        var processor = new OutboxProcessor(store, transport, clock);

        await processor.RunAsync();
        clock.Now += TimeSpan.FromMinutes(1);
        await processor.RunAsync();

        Assert.Equal([entry.Id, entry.Id], transport.Sent.Select(r => r.IdempotencyKey));
        Assert.Empty(store.Entries);
    }

    [Fact]
    public async Task ServerError_KeepsTheEntryAndWaitsWithAGrowingDelay()
    {
        var store = new FakeStore();
        var entry = Entry(1);
        store.Entries.Add(entry);
        var transport = new FakeTransport(_ => Reply(HttpStatusCode.InternalServerError));
        var clock = new ManualClock(T0.AddHours(1));
        var processor = new OutboxProcessor(store, transport, clock);

        var start = clock.Now;
        var first = await processor.RunAsync();
        var tooEarly = await processor.RunAsync();
        clock.Now = first.RetryAtUtc!.Value;
        var second = await processor.RunAsync();

        Assert.Equal(OutboxRunStatus.WaitingForRetry, first.Status);
        Assert.Equal(start.AddSeconds(2), first.RetryAtUtc);
        Assert.Equal(OutboxRunStatus.WaitingForRetry, tooEarly.Status);
        Assert.Equal(2, transport.Sent.Count);
        Assert.Equal(2, entry.Attempts);
        Assert.Equal(start.AddSeconds(2 + 4), second.RetryAtUtc);
        Assert.Equal(OutboxState.Pending, entry.State);
    }

    [Fact]
    public async Task NetworkError_IsRetriedLater()
    {
        var store = new FakeStore();
        var entry = Entry(1);
        store.Entries.Add(entry);
        var processor = new OutboxProcessor(store, new ThrowingTransport(), new ManualClock(T0.AddHours(1)));

        var result = await processor.RunAsync();

        Assert.Equal(OutboxRunStatus.WaitingForRetry, result.Status);
        Assert.Equal(1, entry.Attempts);
        Assert.Equal(OutboxState.Pending, entry.State);
    }

    private sealed class ThrowingTransport : IOutboxTransport
    {
        public Task<OutboxResponse> SendAsync(OutboxRequest request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("no route to host");
    }

    [Fact]
    public async Task BadRequest_MarksFailedWithTheReason_AndIsNeverSentAgain()
    {
        var store = new FakeStore();
        var bad = Entry(1);
        var good = Entry(2, tracking: "APX-20260102");
        store.Entries.AddRange([bad, good]);
        var transport = new FakeTransport(r => r.IdempotencyKey == bad.Id
            ? Reply(HttpStatusCode.BadRequest, "{\"title\":\"One or more validation errors occurred.\",\"errors\":{\"Condition\":[\"The Condition field is invalid.\"]}}")
            : Reply(HttpStatusCode.Created));
        var failed = new List<OutboxEntry>();
        var processor = new OutboxProcessor(store, transport, new ManualClock(T0.AddHours(1)));
        processor.EntryFailed += failed.Add;

        await processor.RunAsync();
        await processor.RunAsync();

        Assert.Equal(OutboxState.Failed, bad.State);
        Assert.Contains("Condition", bad.LastError);
        Assert.Single(failed);
        Assert.Equal(2, transport.Sent.Count);
        Assert.Equal([bad], store.Entries);
    }

    [Fact]
    public async Task Conflict_KeepsTheServersVersionAndStatus_AndContinuesWithTheNextEntry()
    {
        var store = new FakeStore();
        var conflicting = Entry(1, OutboxOperation.UpdateStatus);
        var next = Entry(2, tracking: "APX-20260102");
        store.Entries.AddRange([conflicting, next]);
        var transport = new FakeTransport(r => r.IdempotencyKey == conflicting.Id
            ? Reply(HttpStatusCode.Conflict, "{\"title\":\"Conflict\",\"detail\":\"Shipment was changed\",\"currentVersion\":\"AAAAB9E=\",\"currentStatus\":\"Delivered\"}")
            : Reply(HttpStatusCode.Created));
        OutboxEntry? reported = null;
        var processor = new OutboxProcessor(store, transport, new ManualClock(T0.AddHours(1)));
        processor.EntryConflicted += e => reported = e;

        await processor.RunAsync();

        Assert.Equal(OutboxState.Conflict, conflicting.State);
        Assert.Equal("Delivered", conflicting.ServerStatus);
        Assert.Equal("AAAAB9E=", conflicting.ServerVersion);
        Assert.Same(conflicting, reported);
        Assert.Equal([conflicting], store.Entries);
    }

    [Fact]
    public async Task Unauthorized_PausesSending_UntilTheUserSignsInAgain()
    {
        var store = new FakeStore();
        store.Entries.AddRange([Entry(1), Entry(2)]);
        var answers = new Queue<HttpStatusCode>([HttpStatusCode.Unauthorized, HttpStatusCode.Created, HttpStatusCode.Created]);
        var transport = new FakeTransport(_ => Reply(answers.Dequeue()));
        var signInAsked = 0;
        var processor = new OutboxProcessor(store, transport, new ManualClock(T0.AddHours(1)));
        processor.SignInRequired += () => signInAsked++;

        var first = await processor.RunAsync();
        var paused = await processor.RunAsync();
        processor.ResumeAfterSignIn();
        var resumed = await processor.RunAsync();

        Assert.Equal(OutboxRunStatus.SignInRequired, first.Status);
        Assert.Equal(OutboxRunStatus.SignInRequired, paused.Status);
        Assert.Equal(1, signInAsked);
        Assert.Equal(3, transport.Sent.Count);
        Assert.Equal(OutboxRunStatus.Done, resumed.Status);
        Assert.Empty(store.Entries);
    }

    [Fact]
    public async Task AfterTheMostAttempts_TheEntryIsMarkedFailed()
    {
        var store = new FakeStore();
        var entry = Entry(1);
        entry.Attempts = RetryPolicy.MaxAttempts - 1;
        store.Entries.Add(entry);
        var processor = new OutboxProcessor(store, new FakeTransport(_ => Reply(HttpStatusCode.BadGateway)), new ManualClock(T0.AddHours(1)));

        await processor.RunAsync();

        Assert.Equal(OutboxState.Failed, entry.State);
        Assert.Contains("Gave up", entry.LastError);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 8)]
    [InlineData(8, 256)]
    [InlineData(9, 300)]
    [InlineData(30, 300)]
    public void RetryDelay_DoublesUpToFiveMinutes(int failedAttempts, int expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), RetryPolicy.DelayAfter(failedAttempts));
    }

    [Fact]
    public void RequestBuilder_UsesTheEntryIdAsIdempotencyKey_AndTheBaseVersionAsIfMatch()
    {
        var entry = Entry(1, OutboxOperation.UpdateStatus);
        entry.BaseVersion = "AAAAB9E=";

        var request = OutboxRequestBuilder.Build(entry);

        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("/api/v2/shipments/APX-20260101/status", request.Path);
        Assert.Equal(entry.Id, request.IdempotencyKey);
        Assert.Equal("AAAAB9E=", request.IfMatch);
        Assert.Equal("/api/intakes", OutboxRequestBuilder.Build(Entry(1)).Path);
        Assert.Equal("/api/v2/shipments", OutboxRequestBuilder.Build(Entry(1, OutboxOperation.CreateShipment)).Path);
    }
}
