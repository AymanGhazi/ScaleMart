

namespace Ordering.Domain.ValueObjects
{
    public record OrderItemId
    {
        public Guid Value { get; }

        private OrderItemId(Guid id) => Value = id; 
        public static OrderItemId Of(Guid value)
        {
            ArgumentNullException.ThrowIfNull(value, nameof(value));
            if (value == Guid.Empty)
                throw new DomainExceptions("OrderItemId cannot be an empty GUID.");
            return new OrderItemId(value);
        }
    }
}
