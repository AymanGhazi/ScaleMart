

namespace Ordering.Domain.ValueObjects
{
    public record ProductId
    {
        public Guid Value { get; }

        private ProductId(Guid id) => Value = id;
        public static ProductId Of(Guid value)
        {
            ArgumentNullException.ThrowIfNull(value, nameof(value));
            if (value == Guid.Empty)
                throw new DomainExceptions("ProductId cannot be an empty GUID.");

            return new ProductId(value);
        }

    }
}
