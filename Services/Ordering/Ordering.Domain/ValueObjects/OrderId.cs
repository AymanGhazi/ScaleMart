

namespace Ordering.Domain.ValueObjects
{
    public record OrderId
    {
        public Guid value { get;  }
        private OrderId(Guid id) => value = id;

        public static OrderId Of(Guid value)
        {
            ArgumentNullException.ThrowIfNull(value, nameof(value));
            if (value == Guid.Empty)
                throw new DomainExceptions("OrderId cannot be an empty GUID.");

            return new OrderId(value);
        }
    }
}
