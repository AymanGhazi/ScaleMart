

namespace Ordering.Domain.ValueObjects
{
    public record CustomerId
    {
        public Guid Value { get; }

        private CustomerId(Guid id) => Value = id;

        public static CustomerId Of(Guid value)
        {
            ArgumentNullException.ThrowIfNull(value, nameof(value));

            if(value == Guid.Empty)
                throw new DomainExceptions("CustomerId cannot be an empty GUID.");
            return new CustomerId(value);
        }
    }
}
