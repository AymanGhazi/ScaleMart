using BuildingBlocks.Exceptions;

namespace catalog.API.Exceptions
{
    public class ProductSupportException : NotFoundException
    {
        public ProductSupportException(string query) : base($"try another words or expressions. can not help with this query: {query}" )
        {

        }
    }
}
