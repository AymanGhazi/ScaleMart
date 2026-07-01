using Microsoft.Extensions.VectorData;
using System.ComponentModel.DataAnnotations.Schema;

namespace catalog.API.Models
{
    public class ProductVector
    {
        [VectorStoreKey]
        public Guid Id { get; set; }

        [VectorStoreData]
        public string Name { get; set; } = default!;

        [VectorStoreData]
        public string Description { get; set; } = default!;

        [VectorStoreData]
        public double Price { get; set; }

        [VectorStoreData]
        public string ImageFile { get; set; } = default!;
 
        [NotMapped]
        [VectorStoreVector(Dimensions:1536,DistanceFunction =DistanceFunction.CosineSimilarity)]
        public ReadOnlyMemory<float> Vector { get; set; }
    }
}
