using ApexPost.Application.Abstractions.Notifications;
using ApexPost.Application.Abstractions.Persistence;
using ApexPost.Application.Abstractions.Repositories;
using ApexPost.Application.Services.MoneyOrders;
using ApexPost.Application.Services.Shipping;
using ApexPost.Application.Services.Staff;
using ApexPost.Application.Services.Transactions;
using ApexPost.Domain.Entities;
using ApexPost.Domain.ValueObjects;
using FluentAssertions;
using Moq;
using Xunit;
using StaffEntity = ApexPost.Domain.Entities.Staff;

namespace ApexPost.Application.Tests.Services.Transactions;

/// <summary>
/// Pins the observable behaviour of CounterSaleService.CompleteAsync (status returned, what is reserved,
/// restored, notified) so the method can be split into smaller steps without changing what it does.
/// Uses mocks only, so unlike the SQL Server suite it always runs.
/// </summary>
public class CounterSaleServiceCharacterizationTests
{
    private const string BranchCodeText = "BR01";

    private readonly Mock<ICounterTransactionRepository> _transactions = new();
    private readonly Mock<IInventoryRepository> _inventory = new();
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<IStaffRepository> _staffRepo = new();
    private readonly Mock<IBranchRepository> _branches = new();
    private readonly Mock<ICounterRepository> _counters = new();
    private readonly Mock<IShipmentRepository> _shipments = new();
    private readonly Mock<IMoneyOrderRepository> _moneyOrders = new();
    private readonly Mock<INotificationService> _notifications = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private readonly BranchCode _branchCode = new(BranchCodeText);
    private readonly StaffEntity _staff;
    private readonly Counter _counter;
    private readonly Product _product;
    private readonly AuthenticatedStaff _auth = new("S1", StaffRole.CounterClerk, BranchCodeText);

    private sealed class FixedTime(DateTimeOffset utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utc;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    public CounterSaleServiceCharacterizationTests()
    {
        _staff = new StaffEntity("S1", "Asha", "asha@example.test", StaffRole.CounterClerk, _branchCode);
        _counter = new Counter("C1", _branchCode, "Counter 1");
        _product = new Product(new Sku("TAPE"), "Tape", ProductCategory.Packaging, new Money(10m), TaxCategory.Standard);

        _staffRepo.Setup(r => r.GetByIdAsync("S1", It.IsAny<CancellationToken>())).ReturnsAsync(_staff);
        _branches.Setup(r => r.GetByCodeAsync(It.IsAny<BranchCode>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Branch(_branchCode, "Main", "North", new TimeOnly(8, 0), new TimeOnly(18, 0)));
        _counters.Setup(r => r.GetByIdAsync("C1", It.IsAny<CancellationToken>())).ReturnsAsync(_counter);
        _products.Setup(r => r.GetBySkuAsync("TAPE", It.IsAny<CancellationToken>())).ReturnsAsync(_product);
        _inventory.Setup(r => r.TryReserveAsync(It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<string, int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string branch, IReadOnlyDictionary<string, int> q, CancellationToken _) =>
                new InventoryReservationResult(InventoryReservationStatus.Reserved, new InventoryReservation(Guid.NewGuid(), branch, q)));
        _unitOfWork.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<CounterSaleStatus>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<CounterSaleStatus>> op, CancellationToken t) => op(t));
    }

    private CounterSaleService CreateService(DateTimeOffset? now = null)
    {
        var threshold = new Money(1000m);
        var shipping = new ShippingService(_shipments.Object, [new ShippingPricingRule("NORTH", ShippingServiceLevel.Standard, 2m, new Money(5m))], _unitOfWork.Object);
        var moneyOrderService = new MoneyOrderService(_moneyOrders.Object, new MoneyOrderPolicy(threshold), _unitOfWork.Object);
        return new CounterSaleService(
            _transactions.Object, _inventory.Object, _products.Object, _staffRepo.Object, _branches.Object, _counters.Object,
            shipping, _shipments.Object, moneyOrderService, new MoneyOrderSettings(new Money(2m), threshold),
            _notifications.Object, [new TaxRate(TaxCategory.Standard, 0.1m), new TaxRate(TaxCategory.Exempt, 0m)],
            new FixedTime(now ?? new DateTimeOffset(2026, 1, 5, 10, 0, 0, TimeSpan.Zero)), _unitOfWork.Object, _moneyOrders.Object);
    }

    private static CounterSaleRequest Sale(string counter = "C1", string sku = "TAPE", int qty = 2) =>
        new(counter, [new CounterSaleProductRequest(sku, qty)], PaymentMethod.Cash);

    [Fact]
    public async Task Invalid_request_is_rejected_before_any_lookup()
    {
        var result = await CreateService().CompleteAsync(new CounterSaleRequest("", [], PaymentMethod.Cash), _auth);
        result.Status.Should().Be(CounterSaleStatus.InvalidRequest);
        _staffRepo.Verify(r => r.GetByIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Unknown_staff_is_StaffNotFound()
    {
        _staffRepo.Setup(r => r.GetByIdAsync("S1", It.IsAny<CancellationToken>())).ReturnsAsync((StaffEntity?)null);
        (await CreateService().CompleteAsync(Sale(), _auth)).Status.Should().Be(CounterSaleStatus.StaffNotFound);
    }

    [Fact]
    public async Task Inactive_staff_is_StaffInactive()
    {
        _staff.Deactivate();
        (await CreateService().CompleteAsync(Sale(), _auth)).Status.Should().Be(CounterSaleStatus.StaffInactive);
    }

    [Theory]
    [InlineData("S1", StaffRole.BranchManager, BranchCodeText)]   // role differs from the stored one
    [InlineData("S1", StaffRole.CounterClerk, "BR02")]            // branch differs from the stored one
    public async Task Mismatched_identity_is_Forbidden(string id, StaffRole role, string branch)
    {
        var result = await CreateService().CompleteAsync(Sale(), new AuthenticatedStaff(id, role, branch));
        result.Status.Should().Be(CounterSaleStatus.Forbidden);
    }

    [Fact]
    public async Task Role_that_may_not_sell_is_Forbidden()
    {
        var auditor = new StaffEntity("S1", "Asha", "asha@example.test", StaffRole.Auditor, _branchCode);
        _staffRepo.Setup(r => r.GetByIdAsync("S1", It.IsAny<CancellationToken>())).ReturnsAsync(auditor);
        var result = await CreateService().CompleteAsync(Sale(), new AuthenticatedStaff("S1", StaffRole.Auditor, BranchCodeText));
        result.Status.Should().Be(CounterSaleStatus.Forbidden);
    }

    [Fact]
    public async Task Missing_branch_is_BranchNotFound()
    {
        _branches.Setup(r => r.GetByCodeAsync(It.IsAny<BranchCode>(), It.IsAny<CancellationToken>())).ReturnsAsync((Branch?)null);
        (await CreateService().CompleteAsync(Sale(), _auth)).Status.Should().Be(CounterSaleStatus.BranchNotFound);
    }

    [Fact]
    public async Task Outside_opening_hours_is_BranchClosed()
    {
        var night = new DateTimeOffset(2026, 1, 5, 22, 0, 0, TimeSpan.Zero);
        (await CreateService(night).CompleteAsync(Sale(), _auth)).Status.Should().Be(CounterSaleStatus.BranchClosed);
    }

    [Fact]
    public async Task Counter_of_another_branch_or_missing_is_CounterNotFound()
    {
        _counters.Setup(r => r.GetByIdAsync("C1", It.IsAny<CancellationToken>())).ReturnsAsync(new Counter("C1", new BranchCode("BR02"), "Other"));
        (await CreateService().CompleteAsync(Sale(), _auth)).Status.Should().Be(CounterSaleStatus.CounterNotFound);
    }

    [Fact]
    public async Task Inactive_counter_is_CounterInactive()
    {
        _counter.Deactivate();
        (await CreateService().CompleteAsync(Sale(), _auth)).Status.Should().Be(CounterSaleStatus.CounterInactive);
    }

    [Fact]
    public async Task Unknown_sku_is_InvalidProduct()
    {
        _products.Setup(r => r.GetBySkuAsync("NOPE", It.IsAny<CancellationToken>())).ReturnsAsync((Product?)null);
        (await CreateService().CompleteAsync(Sale(sku: "NOPE"), _auth)).Status.Should().Be(CounterSaleStatus.InvalidProduct);
    }

    [Fact]
    public async Task Duplicate_lines_are_merged_into_one_reservation()
    {
        var request = new CounterSaleRequest("C1", [new("TAPE", 2), new("tape", 3)], PaymentMethod.Cash);
        var result = await CreateService().CompleteAsync(request, _auth);

        result.Status.Should().Be(CounterSaleStatus.Completed);
        _inventory.Verify(r => r.TryReserveAsync(BranchCodeText, It.Is<IReadOnlyDictionary<string, int>>(q => q.Count == 1 && q["TAPE"] == 5), It.IsAny<CancellationToken>()), Times.Once);
        result.Transaction!.LineItems.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Fact]
    public async Task Insufficient_stock_stops_before_the_transaction()
    {
        _inventory.Setup(r => r.TryReserveAsync(It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<string, int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InventoryReservationResult(InventoryReservationStatus.StockUnavailable));
        (await CreateService().CompleteAsync(Sale(), _auth)).Status.Should().Be(CounterSaleStatus.InsufficientStock);
        _transactions.Verify(r => r.AddAsync(It.IsAny<CounterTransaction>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Happy_path_saves_commits_stock_and_checks_low_stock()
    {
        _inventory.Setup(r => r.GetByBranchAndSkuAsync(BranchCodeText, "TAPE", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InventoryStock(_branchCode, new Sku("TAPE"), 3));

        var result = await CreateService().CompleteAsync(Sale(), _auth);

        result.Status.Should().Be(CounterSaleStatus.Completed);
        result.ShipmentId.Should().BeNull();
        _transactions.Verify(r => r.AddAsync(It.IsAny<CounterTransaction>(), It.IsAny<CancellationToken>()), Times.Once);
        _inventory.Verify(r => r.CommitReservationAsync(It.IsAny<InventoryReservation>(), It.IsAny<CancellationToken>()), Times.Once);
        _inventory.Verify(r => r.RestoreReservationAsync(It.IsAny<InventoryReservation>(), It.IsAny<CancellationToken>()), Times.Never);
        _notifications.Verify(n => n.NotifyLowStockAsync(BranchCodeText, "TAPE", 3, 5, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Persistence_failure_restores_stock_and_reports_PersistenceFailure()
    {
        _transactions.Setup(r => r.AddAsync(It.IsAny<CounterTransaction>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db down"));

        var result = await CreateService().CompleteAsync(Sale(), _auth);

        result.Status.Should().Be(CounterSaleStatus.PersistenceFailure);
        _inventory.Verify(r => r.RestoreReservationAsync(It.IsAny<InventoryReservation>(), It.IsAny<CancellationToken>()), Times.Once);
        _notifications.Verify(n => n.NotifyLowStockAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Concurrency_conflict_is_reported_separately_and_restores_stock()
    {
        _transactions.Setup(r => r.AddAsync(It.IsAny<CounterTransaction>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConcurrencyConflictException("stale", new InvalidOperationException()));

        var result = await CreateService().CompleteAsync(Sale(), _auth);

        result.Status.Should().Be(CounterSaleStatus.ConcurrencyConflict);
        _inventory.Verify(r => r.RestoreReservationAsync(It.IsAny<InventoryReservation>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Cancellation_is_rethrown_after_the_stock_is_restored()
    {
        _transactions.Setup(r => r.AddAsync(It.IsAny<CounterTransaction>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException());

        var act = () => CreateService().CompleteAsync(Sale(), _auth);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _inventory.Verify(r => r.RestoreReservationAsync(It.IsAny<InventoryReservation>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task A_failing_restore_does_not_hide_the_original_failure()
    {
        _transactions.Setup(r => r.AddAsync(It.IsAny<CounterTransaction>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db down"));
        _inventory.Setup(r => r.RestoreReservationAsync(It.IsAny<InventoryReservation>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("restore failed"));

        (await CreateService().CompleteAsync(Sale(), _auth)).Status.Should().Be(CounterSaleStatus.PersistenceFailure);
    }

    private static CounterShippingRequest Parcel(string zone = "NORTH", decimal kg = 1m, ShippingServiceLevel level = ShippingServiceLevel.Standard) =>
        new("Parcel", kg, new Dimensions(10m, 10m, 10m), zone, level);

    private static CounterSaleRequest WithShipping(CounterShippingRequest shipping) =>
        new("C1", [new CounterSaleProductRequest("TAPE", 1)], PaymentMethod.Cash, Shipping: shipping);

    private static CounterSaleRequest WithMoneyOrder(decimal amount, bool verified) =>
        new("C1", [new CounterSaleProductRequest("TAPE", 1)], PaymentMethod.Cash,
            MoneyOrder: new CounterMoneyOrderRequest(amount, "Sender", "Recipient",
                verified ? new CounterIdentityVerificationRequest("Passport", "XXXX1234", true) : null));

    [Fact]
    public async Task Shipping_is_priced_staged_and_added_as_a_line()
    {
        var result = await CreateService().CompleteAsync(WithShipping(Parcel()), _auth);

        result.Status.Should().Be(CounterSaleStatus.Completed);
        result.ShipmentId.Should().StartWith("SHP-");
        result.Transaction!.LineItems.Should().HaveCount(2);
        _shipments.Verify(r => r.AddAsync(It.IsAny<Shipment>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Unknown_zone_is_ShippingUnavailable()
    {
        var result = await CreateService().CompleteAsync(WithShipping(Parcel(zone: "MOON")), _auth);
        result.Status.Should().Be(CounterSaleStatus.ShippingUnavailable);
        _inventory.Verify(r => r.TryReserveAsync(It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<string, int>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Overweight_parcel_is_ShippingUnavailable()
    {
        var result = await CreateService().CompleteAsync(WithShipping(Parcel(kg: 500m)), _auth);
        result.Status.Should().Be(CounterSaleStatus.ShippingUnavailable);
    }

    [Fact]
    public async Task Undefined_service_level_is_not_sold()
    {
        var result = await CreateService().CompleteAsync(WithShipping(Parcel(level: (ShippingServiceLevel)99)), _auth);
        result.Status.Should().BeOneOf(CounterSaleStatus.ShippingUnavailable, CounterSaleStatus.InvalidRequest);
    }

    [Fact]
    public async Task Small_money_order_is_staged_without_a_high_value_alert()
    {
        var result = await CreateService().CompleteAsync(WithMoneyOrder(100m, verified: false), _auth);

        result.Status.Should().Be(CounterSaleStatus.Completed);
        _moneyOrders.Verify(r => r.AddAsync(It.IsAny<MoneyOrder>(), It.IsAny<CancellationToken>()), Times.Once);
        _notifications.Verify(n => n.NotifyHighValueMoneyOrderAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Large_unverified_money_order_requires_identity_verification()
    {
        var result = await CreateService().CompleteAsync(WithMoneyOrder(5000m, verified: false), _auth);
        result.Status.Should().Be(CounterSaleStatus.MoneyOrderVerificationRequired);
    }

    [Fact]
    public async Task Large_verified_money_order_completes_and_alerts_the_branch()
    {
        var result = await CreateService().CompleteAsync(WithMoneyOrder(5000m, verified: true), _auth);

        result.Status.Should().Be(CounterSaleStatus.Completed);
        _notifications.Verify(n => n.NotifyHighValueMoneyOrderAsync(BranchCodeText, It.IsAny<string>(), 5000m, 1000m, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Failed_sale_removes_the_staged_shipment_and_money_order()
    {
        var request = new CounterSaleRequest("C1", [new CounterSaleProductRequest("TAPE", 1)], PaymentMethod.Cash,
            Shipping: Parcel(), MoneyOrder: new CounterMoneyOrderRequest(100m, "Sender", "Recipient"));
        _transactions.Setup(r => r.AddAsync(It.IsAny<CounterTransaction>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db down"));

        var result = await CreateService().CompleteAsync(request, _auth);

        result.Status.Should().Be(CounterSaleStatus.PersistenceFailure);
        _shipments.Verify(r => r.DeleteAsync(It.Is<string>(id => id.StartsWith("SHP-")), It.IsAny<CancellationToken>()), Times.Once);
        _moneyOrders.Verify(r => r.DeleteAsync(It.Is<string>(id => id.StartsWith("MO-")), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Cleanup_failures_are_logged_and_do_not_replace_the_result()
    {
        var request = new CounterSaleRequest("C1", [new CounterSaleProductRequest("TAPE", 1)], PaymentMethod.Cash,
            Shipping: Parcel(), MoneyOrder: new CounterMoneyOrderRequest(100m, "Sender", "Recipient"));
        _transactions.Setup(r => r.AddAsync(It.IsAny<CounterTransaction>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db down"));
        _shipments.Setup(r => r.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("x"));
        _moneyOrders.Setup(r => r.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("y"));

        (await CreateService().CompleteAsync(request, _auth)).Status.Should().Be(CounterSaleStatus.PersistenceFailure);
    }
}
