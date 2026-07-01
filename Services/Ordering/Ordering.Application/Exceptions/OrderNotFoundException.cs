

namespace Ordering.Application.Exceptions
{
    public class OrderNotFoundException :Exception
    {
        public OrderNotFoundException(string message) : base(message)
        {

        }
        public OrderNotFoundException(Guid Id) : base($"Order \"{Id}\" was not found. ")
        {

        }
    }
}
