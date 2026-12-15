using System.ComponentModel.DataAnnotations;

public class ProductGetAllResponseDto{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public string? ImageUrl { get; set; }
    public string? Category { get; set; }
    public string? SaleType { get; set; }
    public string? AffiliateLink { get; set; }
    public bool IsActive { get; set; }
}

public class ProductPagedResultDto
{
    public List<ProductGetAllResponseDto> Itens { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; }
    public int Len { get; set; }
    public int TotalPages => Len == 0 ? 0 : (int)Math.Ceiling((double)Total / Len);
}