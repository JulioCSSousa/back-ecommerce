using System.ComponentModel.DataAnnotations;

namespace EcommerceApi.Models.Dto.Products.Request
{
    public class ProductUpdateRequestDto
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public decimal? Price { get; set; }
        public int? Stock { get; set; }
        public string? ImageUrl { get; set; }
        public string? Category { get; set; }
        public string? SaleType { get; set; }
        public string? AffiliateLink { get; set; }
    }
}
