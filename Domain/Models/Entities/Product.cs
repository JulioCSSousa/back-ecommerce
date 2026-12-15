using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;

public class Product
{
    public Guid Id { get; private set; } 
    [Required(ErrorMessage="Name is Required")]
    [MaxLength(100)]
    public string Name { get; private set; } = "";
    [MaxLength(1000)]
    public string? Description { get; private set;} = "";
    [Required(ErrorMessage = "Price is Required")]
    public decimal Price { get; private set; } = 0;
    [MaxLength(1000)]
    public string? ImageUrl { get; private set; } = "";
    [MaxLength(60)]
    public string? Category { get; private set; }
    [MaxLength(50)]
    public string? SaleType { get; private set; }
    [MaxLength(2048)]
    public string? AffiliateLink { get; private set; }
    public bool IsActive { get; private set; } = true;
    // Construtor privado para Entity Framework
    public int Stock { get; set; }
    private Product() { }

    // Construtor principal
    public Product(string name, string? description, decimal price, string? imageUrl, string? category, int stock, bool isActive)
    {
        Id = Guid.NewGuid(); 
        SetName(name);
        SetDescription(description);
        SetPrice(price);
        SetImage(imageUrl);
        SetCategory(category);
        SetStock(stock);
        SetActive(isActive && stock > 0);
    }

    public void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new NullReferenceException("O nome do produto não pode ser vazio.");
        Name = name;
    }

    public void SetDescription(string? description)
    {
        Description = description;
    }

    public void SetPrice(decimal price)
    {
        if (price < 0)
            throw new ArgumentException("The price must be higher than zero.");
        
        Price = price;
    }

    public void SetImage(string? url)
    {
        ImageUrl = url;
    }

    // Método para atualizar várias propriedades de uma vez
    public void Update(string name, string description, decimal price, string imageUrl)
    {
        SetName(name);
        SetDescription(description);
        SetPrice(price);
        SetImage(imageUrl);
    }
    public void SetCategory(string category){
        Category = category;
    }

    public void SetSaleType(string? saleType)
    {
        SaleType = saleType;
    }

    public void SetAffiliateLink(string? affiliateLink)
    {
        AffiliateLink = affiliateLink;
    }

    public void SetActive(bool isActive)
    {
        if (isActive && Stock == 0)
            throw new InvalidOperationException("Um produto sem estoque não pode ser ativado.");

        IsActive = isActive;
    }

    public void SetStock(int stock)
    {
        if (stock < 0)
            throw new ArgumentException("Stock cannot be negative.");

        Stock = stock;
        if (stock == 0)
            IsActive = false;
    }
}
