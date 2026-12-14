using ApexPost.Application.Abstractions.Repositories;
using ApexPost.Application.Abstractions.Persistence;
using ApexPost.Application.Abstractions.Notifications;
using ApexPost.Application.Validation;
using ApexPost.Application.Services.Staff;
using ApexPost.Application.Services.Shipping;
using ApexPost.Application.Services.MoneyOrders;
using ApexPost.Application.Services.Products;
using ApexPost.Domain.Entities;
using ApexPost.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using StaffEntity = ApexPost.Domain.Entities.Staff;

namespace ApexPost.Application.Services.Transactions;

public sealed class CounterSaleService
{
    private const int LowStockReorderLevel = 5;
    private readonly ICounterTransactionRepository _transactionRepository;
    private readonly IInventoryRepository _inventoryRepository;
    private readonly IProductRepository _productRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IBranchRepository _branchRepository;
    private readonly ICounterRepository _counterRepository;
    private readonly ShippingService _shippingService;
    private readonly IShipmentRepository _shipmentRepository;
    private readonly IReadOnlyCollection<TaxRate> _taxRates;
    private readonly TimeProvider _timeProvider;
    private readonly MoneyOrderService _moneyOrderService;
    private readonly MoneyOrderSettings _moneyOrderSettings;
    private readonly INotificationService _notifications;
    private readonly ProductCatalogCache? _productCatalogCache;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<CounterSaleService>? _logger;
    private readonly IMoneyOrderRepository _moneyOrderRepository;

    public CounterSaleService(
        ICounterTransactionRepository transactionRepository,
        IInventoryRepository inventoryRepository,
        IProductRepository productRepository,
        IStaffRepository staffRepository,
        IBranchRepository branchRepository,
        ICounterRepository counterRepository,
        ShippingService shippingService,
        IShipmentRepository shipmentRepository,
        MoneyOrderService moneyOrderService,
        MoneyOrderSettings moneyOrderSettings,
        INotificationService notifications,
        IEnumerable<TaxRate> taxRates,
        TimeProvider timeProvider,
        IUnitOfWork unitOfWork,
        IMoneyOrderRepository moneyOrderRepository,
        ProductCatalogCache? productCatalogCache = null,
        ILogger<CounterSaleService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(transactionRepository);
        ArgumentNullException.ThrowIfNull(inventoryRepository);
        ArgumentNullException.ThrowIfNull(productRepository);
        ArgumentNullException.ThrowIfNull(staffRepository);
        ArgumentNullException.ThrowIfNull(branchRepository);
        ArgumentNullException.ThrowIfNull(counterRepository);
        ArgumentNullException.ThrowIfNull(shippingService);
        ArgumentNullException.ThrowIfNull(shipmentRepository);
        ArgumentNullException.ThrowIfNull(moneyOrderService);
        ArgumentNullException.ThrowIfNull(moneyOrderSettings);
        ArgumentNullException.ThrowIfNull(notifications);
        ArgumentNullException.ThrowIfNull(taxRates);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(moneyOrderRepository);

        _transactionRepository = transactionRepository;
        _inventoryRepository = inventoryRepository;
        _productRepository = productRepository;
        _staffRepository = staffRepository;
        _branchRepository = branchRepository;
        _counterRepository = counterRepository;
        _shippingService = shippingService;
        _shipmentRepository = shipmentRepository;
        _moneyOrderService = moneyOrderService;
        _moneyOrderSettings = moneyOrderSettings;
        _notifications = notifications;
        _taxRates = taxRates.ToArray();
        _timeProvider = timeProvider;
        _productCatalogCache = productCatalogCache;
        _unitOfWork = unitOfWork;
        _moneyOrderRepository = moneyOrderRepository;
        _logger = logger;
    }

    public async Task<CounterSaleResult> CompleteAsync(
        CounterSaleRequest request,
        AuthenticatedStaff authenticatedStaff,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(authenticatedStaff);
        if (!AttributeObjectValidator.TryValidateObjectGraph(request, out _) || !CounterSaleRequestValidator.IsValid(request))
        {
            return new CounterSaleResult(CounterSaleStatus.InvalidRequest);
        }

        var (callerFailure, caller) = await ResolveCallerAsync(request, authenticatedStaff, cancellationToken);
        if (callerFailure is { } callerStatus)
        {
            return new CounterSaleResult(callerStatus);
        }

        var branchCode = caller!.BranchCode;
        var (productFailure, products, quantities) = await ResolveProductsAsync(request, cancellationToken);
        if (productFailure is { } productStatus)
        {
            return new CounterSaleResult(productStatus);
        }

        var (shippingFailure, shippingPrice) = PriceShipping(request);
        if (shippingFailure is { } shippingStatus)
        {
            return new CounterSaleResult(shippingStatus);
        }

        var transactionId = $"TXN-{Guid.NewGuid():N}";
        var shipmentId = request.Shipping is null ? null : $"SHP-{Guid.NewGuid():N}";
        var (moneyOrderFailure, moneyOrder) = PrepareMoneyOrder(request, branchCode, transactionId);
        if (moneyOrderFailure is { } moneyOrderStatus)
        {
            return new CounterSaleResult(moneyOrderStatus);
        }

        var (paymentFailure, transaction) = BuildTransaction(
            request, caller, transactionId, shipmentId, products, shippingPrice, moneyOrder);
        if (paymentFailure is { } paymentStatus)
        {
            return new CounterSaleResult(paymentStatus);
        }

        // Reserve stock first (outside the transaction so we can restore it if the transaction fails)
        var (reservationFailure, inventoryReservation) = await ReserveStockAsync(branchCode, quantities, cancellationToken);
        if (reservationFailure is { } reservationStatus)
        {
            return new CounterSaleResult(reservationStatus);
        }

        // Execute the entire sale (shipment, money order, transaction, stock commit)
        // in a single database transaction via ExecuteInTransactionAsync.
        // If anything fails, the transaction rolls back and we restore the stock reservation.
        try
        {
            var result = await _unitOfWork.ExecuteInTransactionAsync(
                token => PersistSaleAsync(request, branchCode, transactionId, shipmentId, moneyOrder, transaction!, inventoryReservation, token),
                cancellationToken);

            if (result == CounterSaleStatus.InsufficientStock)
            {
                return new CounterSaleResult(CounterSaleStatus.InsufficientStock);
            }
        }
        catch (Exception persistenceException)
        {
            await CompensateFailedSaleAsync(request, inventoryReservation, moneyOrder, shipmentId);

            if (persistenceException is OperationCanceledException)
            {
                throw;
            }

            return ToPersistenceFailure(persistenceException, request);
        }

        await SendPostSaleNotificationsAsync(branchCode, moneyOrder, quantities);
        return new CounterSaleResult(CounterSaleStatus.Completed, transaction, shipmentId);
    }

    /// <summary>The writes of one sale, run inside the single database transaction: shipment, money order, transaction, stock commit.</summary>
    private async Task<CounterSaleStatus> PersistSaleAsync(
        CounterSaleRequest request,
        BranchCode branchCode,
        string transactionId,
        string? shipmentId,
        MoneyOrder? moneyOrder,
        CounterTransaction transaction,
        InventoryReservation? inventoryReservation,
        CancellationToken token)
    {
        if (request.Shipping is not null)
        {
            var shipping = request.Shipping;
            await _shippingService.CreateShipmentAsync(
                shipmentId!,
                shipping.ItemType,
                shipping.WeightKg,
                shipping.Dimensions,
                shipping.DestinationZone,
                shipping.ServiceLevel,
                token,
                branchCode,
                transactionId);
        }

        if (moneyOrder is not null)
        {
            await _moneyOrderService.StagePreparedAsync(moneyOrder, token);
        }

        await _transactionRepository.AddAsync(transaction, token);

        // Commit the stock reservation (makes the stock decrease permanent)
        if (inventoryReservation is not null)
        {
            await _inventoryRepository.CommitReservationAsync(inventoryReservation, token);
        }

        return CounterSaleStatus.Completed;
    }

    private sealed record SaleCaller(StaffEntity Staff, BranchCode BranchCode, Counter Counter);

    /// <summary>Checks who is selling and where: staff, role, branch, opening hours and counter.</summary>
    private async Task<(CounterSaleStatus? Failure, SaleCaller? Caller)> ResolveCallerAsync(
        CounterSaleRequest request,
        AuthenticatedStaff authenticatedStaff,
        CancellationToken cancellationToken)
    {
        var staff = await _staffRepository.GetByIdAsync(authenticatedStaff.Id, cancellationToken);
        if (staff is null)
        {
            return (CounterSaleStatus.StaffNotFound, null);
        }

        if (!staff.IsActive)
        {
            return (CounterSaleStatus.StaffInactive, null);
        }

        if (staff.Role != authenticatedStaff.Role ||
            staff.HomeBranchCode.Value != authenticatedStaff.BranchCode ||
            staff.Role is not (StaffRole.CounterClerk or StaffRole.BranchManager or StaffRole.Administrator))
        {
            return (CounterSaleStatus.Forbidden, null);
        }

        BranchCode branchCode;
        try
        {
            branchCode = new BranchCode(authenticatedStaff.BranchCode);
        }
        catch (ArgumentException)
        {
            return (CounterSaleStatus.Forbidden, null);
        }

        var branch = await _branchRepository.GetByCodeAsync(branchCode, cancellationToken);
        if (branch is null)
        {
            return (CounterSaleStatus.BranchNotFound, null);
        }

        if (!branch.IsOpenAt(TimeOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime)))
        {
            return (CounterSaleStatus.BranchClosed, null);
        }

        var counter = await _counterRepository.GetByIdAsync(request.CounterId, cancellationToken);
        if (counter is null || counter.BranchCode != branchCode)
        {
            return (CounterSaleStatus.CounterNotFound, null);
        }

        return counter.IsActive
            ? (null, new SaleCaller(staff, branchCode, counter))
            : (CounterSaleStatus.CounterInactive, null);
    }

    /// <summary>Merges duplicate SKUs into one quantity each and loads the matching products.</summary>
    private async Task<(CounterSaleStatus? Failure, List<(Product Product, int Quantity)> Products, Dictionary<string, int> Quantities)>
        ResolveProductsAsync(CounterSaleRequest request, CancellationToken cancellationToken)
    {
        var products = new List<(Product Product, int Quantity)>();
        var quantities = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in request.Products)
        {
            Sku sku;
            try
            {
                sku = new Sku(line.Sku);
            }
            catch (ArgumentException)
            {
                return (CounterSaleStatus.InvalidProduct, products, quantities);
            }

            quantities[sku.Value] = checked(quantities.GetValueOrDefault(sku.Value) + line.Quantity);
        }

        foreach (var (sku, quantity) in quantities)
        {
            var product = _productCatalogCache is null
                ? await _productRepository.GetBySkuAsync(sku, cancellationToken)
                : await _productCatalogCache.GetBySkuAsync(sku, cancellationToken);
            if (product is null)
            {
                return (CounterSaleStatus.InvalidProduct, products, quantities);
            }

            products.Add((product, quantity));
        }

        return (null, products, quantities);
    }

    /// <summary>Prices the optional shipping line and checks the parcel can be shipped at all.</summary>
    private (CounterSaleStatus? Failure, Money? Price) PriceShipping(CounterSaleRequest request)
    {
        if (request.Shipping is null)
        {
            return (null, null);
        }

        if (!Enum.IsDefined(request.Shipping.ServiceLevel))
        {
            return (CounterSaleStatus.ShippingUnavailable, null);
        }

        try
        {
            var price = _shippingService.CalculatePrice(
                request.Shipping.DestinationZone,
                request.Shipping.ServiceLevel,
                new Weight(request.Shipping.WeightKg));
            _ = new Shipment(
                "validation-only",
                request.Shipping.ItemType,
                new Weight(request.Shipping.WeightKg),
                request.Shipping.Dimensions,
                request.Shipping.DestinationZone,
                request.Shipping.ServiceLevel);
            return (null, price);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return (CounterSaleStatus.ShippingUnavailable, null);
        }
    }

    private (CounterSaleStatus? Failure, MoneyOrder? MoneyOrder) PrepareMoneyOrder(
        CounterSaleRequest request,
        BranchCode branchCode,
        string transactionId)
    {
        if (request.MoneyOrder is null)
        {
            return (null, null);
        }

        try
        {
            IdentityVerification? verification = request.MoneyOrder.IdentityVerification is { } suppliedVerification
                ? new IdentityVerification(
                    $"IDV-{Guid.NewGuid():N}",
                    suppliedVerification.DocumentType,
                    suppliedVerification.MaskedDocumentNumber,
                    suppliedVerification.IsVerified,
                    _timeProvider.GetUtcNow())
                : null;

            var moneyOrder = _moneyOrderService.PrepareForTransaction(
                $"MO-{Guid.NewGuid():N}",
                new Money(request.MoneyOrder.Amount),
                request.MoneyOrder.SenderName,
                request.MoneyOrder.RecipientName,
                _moneyOrderSettings.Fee,
                verification,
                branchCode,
                transactionId);
            return (null, moneyOrder);
        }
        catch (ArgumentException)
        {
            return (CounterSaleStatus.InvalidRequest, null);
        }
        catch (InvalidOperationException)
        {
            return (CounterSaleStatus.MoneyOrderVerificationRequired, null);
        }
    }

    /// <summary>Builds the transaction with its retail, shipping and money-order lines and records the payment.</summary>
    private (CounterSaleStatus? Failure, CounterTransaction? Transaction) BuildTransaction(
        CounterSaleRequest request,
        SaleCaller caller,
        string transactionId,
        string? shipmentId,
        IReadOnlyList<(Product Product, int Quantity)> products,
        Money? shippingPrice,
        MoneyOrder? moneyOrder)
    {
        var transaction = new CounterTransaction(
            transactionId,
            caller.BranchCode,
            caller.Counter.Id,
            caller.Staff.Id,
            _taxRates,
            _timeProvider.GetUtcNow());

        foreach (var (product, quantity) in products)
        {
            transaction.AddLineItem(new TransactionLineItem(
                product.Name,
                "Retail",
                quantity,
                product.UnitPrice,
                product.TaxCategory,
                product.Sku.Value));
        }

        if (shippingPrice is not null)
        {
            var shipping = request.Shipping!;
            transaction.AddLineItem(new TransactionLineItem(
                $"Shipping ({shipping.ItemType}, {shipping.DestinationZone}, {shipping.ServiceLevel}, {shipmentId})",
                "Service",
                1,
                shippingPrice,
                TaxCategory.Standard,
                shipmentId));
        }

        if (moneyOrder is not null)
        {
            transaction.AddLineItem(new TransactionLineItem(
                $"Money order {moneyOrder.Id} for {moneyOrder.RecipientName}",
                "Service",
                1,
                moneyOrder.TotalCost,
                TaxCategory.Exempt));
        }

        try
        {
            transaction.CompletePayment(request.PaymentMethod);
            return (null, transaction);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return (CounterSaleStatus.InvalidRequest, null);
        }
    }

    private async Task<(CounterSaleStatus? Failure, InventoryReservation? Reservation)> ReserveStockAsync(
        BranchCode branchCode,
        Dictionary<string, int> quantities,
        CancellationToken cancellationToken)
    {
        if (quantities.Count == 0)
        {
            return (null, null);
        }

        var reservationResult = await _inventoryRepository.TryReserveAsync(branchCode.Value, quantities, cancellationToken);
        if (reservationResult.Status != InventoryReservationStatus.Reserved)
        {
            return (CounterSaleStatus.InsufficientStock, null);
        }

        return (null, reservationResult.Reservation
            ?? throw new InvalidOperationException("A successful stock reservation must include its rollback token."));
    }

    /// <summary>Undoes what a failed sale left behind: reserved stock and the staged money order and shipment.</summary>
    private async Task CompensateFailedSaleAsync(
        CounterSaleRequest request,
        InventoryReservation? inventoryReservation,
        MoneyOrder? moneyOrder,
        string? shipmentId)
    {
        if (inventoryReservation is not null)
        {
            await TryCleanupAsync(
                () => _inventoryRepository.RestoreReservationAsync(inventoryReservation, CancellationToken.None),
                "stock reservation restore",
                request.CounterId);
        }

        if (moneyOrder is not null)
        {
            await TryCleanupAsync(
                () => _moneyOrderRepository.DeleteAsync(moneyOrder.Id, CancellationToken.None),
                "staged money order removal",
                request.CounterId);
        }

        if (shipmentId is not null)
        {
            await TryCleanupAsync(
                () => _shipmentRepository.DeleteAsync(shipmentId, CancellationToken.None),
                "staged shipment removal",
                request.CounterId);
        }
    }

    private async Task TryCleanupAsync(Func<Task> cleanup, string step, string counterId)
    {
        try
        {
            await cleanup();
        }
        catch (Exception cleanupException)
        {
            _logger?.LogError(cleanupException, "Cleanup step failed after persistence failure ({Step}) for counter {CounterId}.", step, counterId);
        }
    }

    private CounterSaleResult ToPersistenceFailure(Exception persistenceException, CounterSaleRequest request)
    {
        if (persistenceException is ConcurrencyConflictException)
        {
            _logger?.LogWarning(
                persistenceException,
                "Counter sale was rejected by a stock concurrency conflict for counter {CounterId}.",
                request.CounterId);
            return new CounterSaleResult(CounterSaleStatus.ConcurrencyConflict);
        }

        _logger?.LogError(
            persistenceException,
            "Counter sale persistence failed for counter {CounterId}.",
            request.CounterId);
        return new CounterSaleResult(CounterSaleStatus.PersistenceFailure);
    }

    private async Task SendPostSaleNotificationsAsync(
        BranchCode branchCode,
        MoneyOrder? moneyOrder,
        Dictionary<string, int> quantities)
    {
        if (moneyOrder is not null &&
            moneyOrder.Amount.Amount > _moneyOrderSettings.VerificationThreshold.Amount)
        {
            await _notifications.NotifyHighValueMoneyOrderAsync(
                branchCode.Value,
                moneyOrder.Id,
                moneyOrder.Amount.Amount,
                _moneyOrderSettings.VerificationThreshold.Amount,
                CancellationToken.None);
        }

        foreach (var sku in quantities.Keys)
        {
            var current = await _inventoryRepository.GetByBranchAndSkuAsync(branchCode.Value, sku, CancellationToken.None);
            if (current is not null)
            {
                await _notifications.NotifyLowStockAsync(
                    branchCode.Value,
                    current.Sku.Value,
                    current.Quantity,
                    LowStockReorderLevel,
                    CancellationToken.None);
            }
        }
    }

    public async Task<CounterSaleOptions?> GetOptionsAsync(
        AuthenticatedStaff authenticatedStaff,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authenticatedStaff);
        var staff = await _staffRepository.GetByIdAsync(authenticatedStaff.Id, cancellationToken);
        if (staff is null || !staff.IsActive ||
            staff.Role != authenticatedStaff.Role ||
            staff.HomeBranchCode.Value != authenticatedStaff.BranchCode ||
            staff.Role is not (StaffRole.CounterClerk or StaffRole.BranchManager or StaffRole.Administrator))
        {
            return null;
        }

        var branchCode = new BranchCode(staff.HomeBranchCode.Value);
        var branch = await _branchRepository.GetByCodeAsync(branchCode, cancellationToken);
        if (branch is null || !branch.IsOpenAt(TimeOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime)))
        {
            return null;
        }

        var products = _productCatalogCache is null
            ? await _productRepository.GetAllAsync(cancellationToken)
            : await _productCatalogCache.GetAllAsync(cancellationToken);
        var counters = await _counterRepository.GetByBranchAsync(branchCode.Value, cancellationToken);

        return new CounterSaleOptions(
            products,
            counters.Where(counter => counter.IsActive).ToArray(),
            _moneyOrderSettings.Fee.Amount,
            _moneyOrderSettings.VerificationThreshold.Amount);
    }

    public async Task<CounterSaleResult> GetReceiptAsync(
        string transactionId,
        AuthenticatedStaff authenticatedStaff,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authenticatedStaff);
        if (authenticatedStaff.Role is not (StaffRole.CounterClerk or StaffRole.BranchManager or StaffRole.Administrator))
        {
            return new CounterSaleResult(CounterSaleStatus.Forbidden);
        }

        var staff = await _staffRepository.GetByIdAsync(authenticatedStaff.Id, cancellationToken);
        if (staff is null || !staff.IsActive ||
            staff.Role != authenticatedStaff.Role ||
            staff.HomeBranchCode.Value != authenticatedStaff.BranchCode)
        {
            return new CounterSaleResult(CounterSaleStatus.Forbidden);
        }

        var transaction = await _transactionRepository.GetByIdAsync(transactionId, cancellationToken);
        if (transaction is null)
        {
            return new CounterSaleResult(CounterSaleStatus.TransactionNotFound);
        }

        if (authenticatedStaff.Role == StaffRole.Administrator)
        {
            return new CounterSaleResult(CounterSaleStatus.Completed, transaction);
        }

        if (!string.Equals(
                transaction.BranchCode.Value,
                authenticatedStaff.BranchCode,
                StringComparison.OrdinalIgnoreCase) ||
            (authenticatedStaff.Role == StaffRole.CounterClerk &&
             transaction.ClerkId != authenticatedStaff.Id))
        {
            return new CounterSaleResult(CounterSaleStatus.Forbidden);
        }

        return new CounterSaleResult(CounterSaleStatus.Completed, transaction);
    }

}