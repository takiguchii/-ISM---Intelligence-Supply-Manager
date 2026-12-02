using ISM.Application.DTOs.Orders;
using ISM.Application.Interfaces.Orders;
using ISM.Application.Security;
using ISM.Domain.Interfaces;
using ISM.Domain.Modules.Orders;

namespace ISM.Application.Services.Orders;

public sealed class OrderService(IOrderRepository orders, IDishRepository dishes, IUserRepository users, ICurrentUser currentUser) : IOrderService
{
    private int RestaurantId => currentUser.RestaurantId is > 0 ? currentUser.RestaurantId.Value : throw new UnauthorizedAccessException("É necessário estar vinculado a um restaurante.");

    public async Task<IReadOnlyList<OrderResponse>> GetAllAsync(CancellationToken cancellationToken = default) =>
        (await orders.GetAllAsync(RestaurantId, cancellationToken)).Select(order => Map(order)).ToArray();

    public async Task<OrderPage> GetAdminPageAsync(int pageNumber = 1, int pageSize = 10, string? search = null, CancellationToken cancellationToken = default)
    {
        EnsureManager();
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var restaurantId = RestaurantId;
        var page = await orders.GetPageAsync(restaurantId, pageNumber, pageSize, search, cancellationToken);
        var totalCount = await orders.CountAsync(restaurantId, search, cancellationToken);
        var restaurantUsers = await users.GetByRestaurantIdAsync(restaurantId, cancellationToken);
        var names = restaurantUsers.ToDictionary(user => user.Id, user => user.Name);
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return new OrderPage(page.Select(order => Map(order, names)).ToArray(), pageNumber, pageSize, totalCount, totalPages, pageNumber > 1, pageNumber < totalPages);
    }

    public async Task<OrderResponse?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var order = await orders.GetByIdAsync(RestaurantId, id, cancellationToken);
        return order is null ? null : Map(order);
    }

    public async Task<OrderResponse> CreateAsync(CreateOrderRequest request, CancellationToken cancellationToken = default)
    {
        var restaurantId = RestaurantId;
        if (request.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(request.TableReference) || request.TableReference.Trim().Length > 100 || request.Items is null || request.Items.Count is < 1 or > 100)
            throw new InvalidOperationException("Informe a comanda, os itens e um identificador de requisição válido.");
        if (currentUser.Role == IsmRoles.Chef) throw new UnauthorizedAccessException("Este perfil não pode criar pedidos.");

        var existing = await orders.GetByRequestIdAsync(restaurantId, request.RequestId, cancellationToken);
        if (existing is not null)
        {
            EnsureSameRequest(existing, request);
            return Map(existing);
        }
        var order = new Order { RestaurantId = restaurantId, RequestId = request.RequestId, TableReference = request.TableReference.Trim(), CreatedByUserId = currentUser.UserId > 0 ? currentUser.UserId : null };
        foreach (var item in request.Items)
        {
            if (item.DishId <= 0 || item.Quantity is < 1 or > 1000 || item.Observation?.Length > 500)
                throw new InvalidOperationException("Os itens do pedido são inválidos.");
            var dish = await dishes.GetDishByIdAsync(item.DishId, cancellationToken);
            if (dish is null || dish.RestaurantId != restaurantId || !dish.IsActive)
                throw new InvalidOperationException("Um dos pratos não está disponível neste restaurante.");
            order.Items.Add(new OrderItem { RestaurantId = restaurantId, DishId = dish.Id, DishName = dish.Name, Quantity = item.Quantity, UnitPrice = dish.Price, UnitCost = dish.Cost, Observation = item.Observation?.Trim() ?? string.Empty });
        }
        var saved = await orders.AddAsync(order, cancellationToken);
        EnsureSameRequest(saved, request);
        return Map(saved);
    }

    public async Task<OrderResponse?> UpdateAsync(int id, UpdateOrderRequest request, CancellationToken cancellationToken = default)
    {
        EnsureManagerOrCashier();
        var restaurantId = RestaurantId;
        if (string.IsNullOrWhiteSpace(request.TableReference) || request.TableReference.Trim().Length > 100 || request.Items is null || request.Items.Count is < 1 or > 100)
            throw new InvalidOperationException("Informe a comanda e pelo menos um item válido.");
        var order = await orders.GetByIdAsync(restaurantId, id, cancellationToken);
        if (order is null) return null;
        if (order.Version != request.Version) throw new InvalidOperationException("O pedido foi alterado. Atualize a tela e tente novamente.");
        if (order.PaidTabId.HasValue) throw new InvalidOperationException("Pedidos pagos em uma comanda não podem ser editados.");
        if (order.Status == OrderStatus.Cancelled) throw new InvalidOperationException("Pedidos cancelados não podem ser editados.");
        var replacementItems = new List<OrderItem>();
        foreach (var item in request.Items)
        {
            if (item.DishId <= 0 || item.Quantity is < 1 or > 1000 || item.Observation?.Length > 500)
                throw new InvalidOperationException("Os itens do pedido são inválidos.");
            var dish = await dishes.GetDishByIdAsync(item.DishId, cancellationToken);
            if (dish is null || dish.RestaurantId != restaurantId || !dish.IsActive)
                throw new InvalidOperationException("Um dos pratos não está disponível neste restaurante.");
            replacementItems.Add(new OrderItem { RestaurantId = restaurantId, DishId = dish.Id, DishName = dish.Name, Quantity = item.Quantity, UnitPrice = dish.Price, UnitCost = dish.Cost, Observation = item.Observation?.Trim() ?? string.Empty });
        }
        order.TableReference = request.TableReference.Trim();
        order.Items.Clear();
        foreach (var item in replacementItems) order.Items.Add(item);
        order.UpdatedAtUtc = DateTime.UtcNow;
        order.Version++;
        await orders.SaveChangesAsync(cancellationToken);
        return Map(order);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        EnsureManagerOrCashier();
        var order = await orders.GetByIdAsync(RestaurantId, id, cancellationToken);
        if (order is null) return false;
        if (order.PaidTabId.HasValue) throw new InvalidOperationException("Pedidos pagos em uma comanda não podem ser excluídos.");
        await orders.DeleteAsync(order, cancellationToken);
        return true;
    }

    public async Task<OrderResponse?> UpdateStatusAsync(int id, UpdateOrderStatusRequest request, CancellationToken cancellationToken = default)
    {
        var order = await orders.GetByIdAsync(RestaurantId, id, cancellationToken);
        if (order is null) return null;
        if (order.Version != request.Version) throw new InvalidOperationException("O pedido foi alterado. Atualize a tela e tente novamente.");
        var allowed = (order.Status, request.Status) switch
        {
            (OrderStatus.Submitted, OrderStatus.Preparing or OrderStatus.Cancelled) => true,
            (OrderStatus.Preparing, OrderStatus.Ready or OrderStatus.Cancelled) => true,
            (OrderStatus.Ready, OrderStatus.Completed or OrderStatus.Cancelled) => true,
            (OrderStatus.Completed, OrderStatus.Paid or OrderStatus.Cancelled) => true,
            _ => false
        };
        if (!allowed) throw new InvalidOperationException("Transição de status não permitida.");
        if (currentUser.Role == IsmRoles.Chef && request.Status is not (OrderStatus.Preparing or OrderStatus.Ready))
            throw new UnauthorizedAccessException("Este perfil só pode atualizar o preparo do pedido.");
        if (currentUser.Role == IsmRoles.Waiter && request.Status is OrderStatus.Preparing or OrderStatus.Ready)
            throw new UnauthorizedAccessException("Este perfil não pode atualizar o preparo do pedido.");
        order.Status = request.Status;
        order.PaidAtUtc = request.Status == OrderStatus.Paid ? DateTime.UtcNow : null;
        order.UpdatedAtUtc = DateTime.UtcNow;
        order.Version++;
        await orders.SaveChangesAsync(cancellationToken);
        return Map(order);
    }

    private static void EnsureSameRequest(Order order, CreateOrderRequest request)
    {
        var stored = order.Items.Select(item => (item.DishId, item.Quantity, item.Observation)).OrderBy(item => item.DishId).ThenBy(item => item.Quantity).ThenBy(item => item.Observation).ToArray();
        var requested = request.Items.Select(item => (item.DishId, item.Quantity, Observation: item.Observation?.Trim() ?? string.Empty)).OrderBy(item => item.DishId).ThenBy(item => item.Quantity).ThenBy(item => item.Observation).ToArray();
        if (order.TableReference != request.TableReference.Trim() || !stored.SequenceEqual(requested))
            throw new InvalidOperationException("O identificador da requisição já foi usado para outro pedido.");
    }

    private void EnsureManager()
    {
        if (!currentUser.IsManagerOrAbove) throw new UnauthorizedAccessException("Apenas administradores e gerentes podem gerenciar pedidos.");
    }

    private void EnsureManagerOrCashier()
    {
        if (!currentUser.IsManagerOrAbove && currentUser.Role != IsmRoles.Cashier)
            throw new UnauthorizedAccessException("Apenas administradores, gerentes ou caixas podem gerenciar pedidos.");
    }

    private static OrderResponse Map(Order order, IReadOnlyDictionary<int, string>? names = null) => new(
        order.Id,
        order.RequestId,
        order.TableReference,
        order.Status,
        order.CreatedAtUtc,
        order.PaidAtUtc,
        order.Version,
        order.CreatedByUserId,
        order.CreatedByUserId.HasValue && names is not null && names.TryGetValue(order.CreatedByUserId.Value, out var name) ? name : null,
        order.Items.Select(item => new OrderItemResponse(item.DishId, item.DishName, item.Quantity, item.UnitPrice, item.UnitCost, item.Observation)).ToArray(),
        order.PaidTabId,
        order.UpdatedAtUtc);
}
