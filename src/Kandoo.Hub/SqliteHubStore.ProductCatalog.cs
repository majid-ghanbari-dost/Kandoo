using System.Text.Json;
using Kandoo.Core;

namespace Kandoo.Hub;

public sealed partial class SqliteHubStore
{
    internal OperationResult RegisterProduct(OperationRequest request, ProductRegistrationInput input)
    {
        input = input.Validate();
        return Execute(request, transaction =>
        {
            var concrete = (SqliteHubTransaction)transaction;
            var productId = input.ProductId ?? Guid.NewGuid().ToString("D");
            if (concrete.GetProduct(request.StoreId, productId) is not null)
            {
                return Registration(ProductRegistrationStatus.DuplicateProductId);
            }

            var normalized = ProductNameNormalizer.Normalize(input.Name);
            var similarity = ProductNameNormalizer.SimilarityKey(input.Name);
            var storeProducts = concrete.GetProducts()
                .Where(product => product.StoreId == request.StoreId && product.IsActive)
                .ToArray();

            // M-028 §3: identity = name + type + colour + every custom-field value, normalised.
            // A different colour (or type, or custom-field value) is a DIFFERENT product, so the old
            // name-only check that blocked «بادکنک آبی کرومی» after «بادکنک سبز کرومی» is gone.
            var identity = ProductIdentity.Key(input.Name, input.Category, input.Color, input.OperatorFields);
            var duplicate = storeProducts.FirstOrDefault(product =>
                ProductIdentity.Key(
                    product.Name,
                    product.Category,
                    product.Color,
                    concrete.GetProductOperatorFields(request.StoreId, product.ProductId)) == identity);
            if (duplicate is not null)
            {
                // The existing product is named in the answer so the operator can open it and edit.
                return Registration(ProductRegistrationStatus.ExactDuplicate, CandidateProductId: duplicate.ProductId);
            }

            // The barcode is unique on its own (M-028 §3), like the digit tag.
            if (!string.IsNullOrWhiteSpace(input.Barcode) &&
                storeProducts.Any(product => string.Equals(
                    (product.Barcode ?? string.Empty).Trim(),
                    input.Barcode.Trim(),
                    StringComparison.OrdinalIgnoreCase)))
            {
                return Registration(ProductRegistrationStatus.DuplicateProductBarcode);
            }

            if (input.ProductTagNumber is long requestedTag &&
                concrete.GetProductByTag(request.StoreId, requestedTag) is not null)
            {
                return Registration(ProductRegistrationStatus.DuplicateProductTag);
            }

            var tag = concrete.AllocateProductTag(request.StoreId, input.ProductTagNumber);
            var product = new Product(
                request.StoreId,
                productId,
                input.Name!,
                normalized,
                similarity,
                input.UnitPriceRials!.Value,
                1,
                true,
                input.Specification,
                tag,
                input.Category,
                input.Color,
                input.Size,
                input.Material,
                input.Brand,
                input.Barcode,
                input.PurchasePriceRials,
                input.GroupId);
            concrete.SaveProduct(product);
            concrete.SaveProductOperatorFields(request.StoreId, productId, input.OperatorFields ?? Array.Empty<ProductOperatorField>());
            var stock = input.InitialStockMillis!.Value;
            if (stock != 0)
            {
                concrete.AppendInventory(new InventoryEvent(
                    Guid.NewGuid(), request.StoreId, productId, stock, InventoryEventType.Receipt,
                    request.OperationId, request.DeviceId));
            }

            return Registration(ProductRegistrationStatus.Created, product, stock);
        });
    }

    internal OperationResult RetireProduct(OperationRequest request, string productId, int baseVersion)
    {
        return Execute(request, transaction =>
        {
            var current = transaction.GetProduct(request.StoreId, productId);
            if (current is null)
            {
                return JsonSerializer.Serialize(new ProductUpdateResult(ProductUpdateStatus.NotFound), HubJson.Options);
            }

            if (current.Version != baseVersion)
            {
                return JsonSerializer.Serialize(
                    new ProductUpdateResult(ProductUpdateStatus.VersionConflict, current, current.Version), HubJson.Options);
            }

            var retired = current with { IsActive = false, Version = checked(current.Version + 1) };
            transaction.SaveProduct(retired);
            return JsonSerializer.Serialize(
                new ProductUpdateResult(ProductUpdateStatus.Updated, retired, retired.Version), HubJson.Options);
        });
    }

    public Product? GetProductByTag(Guid storeId, long productTagNumber)
    {
        if (storeId == Guid.Empty || productTagNumber <= 0)
        {
            throw new ArgumentException("A store and positive product tag are required.");
        }

        lock (_gate)
        {
            ThrowIfDisposed();
            using var transaction = new SqliteHubTransaction(_connection);
            return transaction.GetProductByTag(storeId, productTagNumber);
        }
    }

    public Product? GetProduct(Guid storeId, string productId)
    {
        if (storeId == Guid.Empty || string.IsNullOrWhiteSpace(productId))
        {
            return null;
        }

        lock (_gate)
        {
            ThrowIfDisposed();
            using var transaction = new SqliteHubTransaction(_connection);
            return transaction.GetProduct(storeId, productId);
        }
    }

    public IReadOnlyList<Product> ListProducts(Guid storeId)
    {
        if (storeId == Guid.Empty)
        {
            throw new ArgumentException("A store is required.", nameof(storeId));
        }

        lock (_gate)
        {
            ThrowIfDisposed();
            using var transaction = new SqliteHubTransaction(_connection);
            return transaction.GetProducts().Where(product => product.StoreId == storeId).ToArray();
        }
    }

    public IReadOnlyList<ProductGroup> GetProductGroups(Guid storeId)
    {
        if (storeId == Guid.Empty)
        {
            throw new ArgumentException("A store is required.", nameof(storeId));
        }

        lock (_gate)
        {
            ThrowIfDisposed();
            using var transaction = new SqliteHubTransaction(_connection);
            return transaction.GetProductGroups(storeId);
        }
    }

    /// <summary>Active products sitting directly in one group (M-028 §8 delete confirmation).</summary>
    public int CountProductsInGroup(Guid storeId, string groupId)
    {
        if (storeId == Guid.Empty || string.IsNullOrWhiteSpace(groupId))
        {
            return 0;
        }

        lock (_gate)
        {
            ThrowIfDisposed();
            using var transaction = new SqliteHubTransaction(_connection);
            return transaction.CountProductsInGroup(storeId, groupId);
        }
    }

    public ProductGroup? GetProductGroup(Guid storeId, string groupId)
    {
        if (storeId == Guid.Empty || string.IsNullOrWhiteSpace(groupId))
        {
            return null;
        }

        lock (_gate)
        {
            ThrowIfDisposed();
            using var transaction = new SqliteHubTransaction(_connection);
            return transaction.GetProductGroup(storeId, groupId);
        }
    }

    public IReadOnlyList<ProductOperatorField> GetProductOperatorFields(Guid storeId, string productId)
    {
        if (storeId == Guid.Empty || string.IsNullOrWhiteSpace(productId))
        {
            throw new ArgumentException("A store and product are required.");
        }

        lock (_gate)
        {
            ThrowIfDisposed();
            using var transaction = new SqliteHubTransaction(_connection);
            return transaction.GetProductOperatorFields(storeId, productId);
        }
    }

    public long GetProductTagHighWatermark(Guid storeId)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            using var transaction = new SqliteHubTransaction(_connection);
            return transaction.GetProductTagHighWatermark(storeId);
        }
    }

    private static string Registration(
        ProductRegistrationStatus status,
        Product? product = null,
        long? stockMillis = null,
        string? CandidateProductId = null) => JsonSerializer.Serialize(
            new ProductRegistrationResponse(status, product, stockMillis, CandidateProductId), HubJson.Options);
}
