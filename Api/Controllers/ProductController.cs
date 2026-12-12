using EcommerceApi.Models.Dto.Products.Request;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/products")]
public class ProductController : Controller
{
    private readonly IUnitOfWork _unitOfWork;

    public ProductController(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    [HttpPost]
    [HttpPost("~/api/admin/products")]
    public async Task<ActionResult> Create(ProductRequestDto model){
        if (model == null){
            return NotFound();
    };
        if (String.IsNullOrEmpty(model.Name))
        {
            return BadRequest("Null name is Invalid");
        }

        if (!model.Price.HasValue || model.Price < 0)
        {
            return BadRequest("A non-negative price is required");
        }


        var product = new Product(
        model.Name,
        model.Description,
        model.Price.Value,
        model.ImageUrl,
        model.Category
        );
        product.SetSaleType(model.SaleType);
        product.SetAffiliateLink(model.AffiliateLink);

        await _unitOfWork.ProductRepository.Create(product);
        await _unitOfWork.CommitAsync();
        return Ok(product);

    }
    [HttpGet]
    public async Task<ActionResult> GetAsync(string? txt=null){
        var products = await _unitOfWork.ProductRepository.GetAsync(txt);
        var productDto = new List<ProductDto>();
        foreach (var product in products)
        {
            productDto.Add(new ProductDto 
            {
                Id = product.Id,
                Name = product.Name,
                Price = product.Price,
                Description = product.Description,
                ImageUrl = product.ImageUrl,
                Category = product.Category,
                SaleType = product.SaleType,
                AffiliateLink = product.AffiliateLink,
                IsActive = product.IsActive
            });
            
        }

        return Ok(productDto);
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    [HttpGet("~/api/admin/products")]
    public async Task<ActionResult> GetAllForAdminAsync()
    {
        var products = await _unitOfWork.ProductRepository.GetAllAsync();
        var productDtos = products.Select(product => new ProductDto
        {
            Id = product.Id,
            Name = product.Name,
            Price = product.Price,
            Description = product.Description,
            ImageUrl = product.ImageUrl,
            Category = product.Category,
            SaleType = product.SaleType,
            AffiliateLink = product.AffiliateLink,
            IsActive = product.IsActive
        });

        return Ok(productDtos);
    }

    [HttpGet("categories/")]
    public async Task<ActionResult> GetByCategoryAsync(string? txt){
        var products = await _unitOfWork.ProductRepository.GetByCategory(txt);
        var productDto = new List<ProductDto>();
        foreach (var product in products)
        {
            productDto.Add(new ProductDto 
            {
                Id = product.Id,
                Name = product.Name,
                Price = product.Price,
                Description = product.Description,
                ImageUrl = product.ImageUrl,
                Category = product.Category,
                SaleType = product.SaleType,
                AffiliateLink = product.AffiliateLink,
                IsActive = product.IsActive
            });
            
        }

        return Ok(productDto);
    }

    [HttpGet("id")]
    public async Task<ActionResult> GetByIdAsync(Guid id){
        if(String.IsNullOrEmpty(id.ToString())){
            return BadRequest("Id empty is inavlid");
        }

        var product = await _unitOfWork.ProductRepository.GetByIdAsync(id);
        if(product == null || !product.IsActive){
            return NotFound("Id not Exists");
        }
        var productDto = new ProductDto{
            Id = product.Id,
            Name = product.Name,
            Price = product.Price,
            Description = product.Description,
            ImageUrl = product.ImageUrl,
            Category = product.Category,
            SaleType = product.SaleType,
            AffiliateLink = product.AffiliateLink,
            IsActive = product.IsActive
        };
        return Ok(productDto);
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    [HttpPut]
    [HttpPut("~/api/admin/products/{id:guid}")]
    public async Task<ActionResult> Update(Guid id, [FromBody] ProductRequestDto productDto){

        if (String.IsNullOrEmpty(id.ToString())){
            return BadRequest("Product not exist");
        }
        var dbproduct = await _unitOfWork.ProductRepository.GetByIdAsync(id);
        if (dbproduct == null)
        {
            return NotFound("Product not found");
        }
        if (!String.IsNullOrEmpty(productDto.Name))
        {
            dbproduct.SetName(productDto.Name);
        }
        if (!String.IsNullOrEmpty(productDto.Description))
        {
            dbproduct.SetDescription(productDto.Description);
        }
        if (productDto.Price.HasValue)
        {
            try
            {
                dbproduct.SetPrice(productDto.Price.Value);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }
        
        if (!String.IsNullOrEmpty(productDto.ImageUrl))
        {
            dbproduct.SetImage(productDto.ImageUrl);
        }
        if (!String.IsNullOrEmpty(productDto.Category))
        {
            dbproduct.SetCategory(productDto.Category);
        }
        if (productDto.SaleType != null)
        {
            dbproduct.SetSaleType(productDto.SaleType);
        }
        if (productDto.AffiliateLink != null)
        {
            dbproduct.SetAffiliateLink(productDto.AffiliateLink);
        }

        await _unitOfWork.ProductRepository.Update(dbproduct);
        await _unitOfWork.CommitAsync();
        return Ok(new ProductDto
        {
            Id = dbproduct.Id,
            Name = dbproduct.Name,
            Price = dbproduct.Price,
            Description = dbproduct.Description,
            ImageUrl = dbproduct.ImageUrl,
            Category = dbproduct.Category,
            SaleType = dbproduct.SaleType,
            AffiliateLink = dbproduct.AffiliateLink,
            IsActive = dbproduct.IsActive
        });
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    [HttpDelete]
    [HttpDelete("~/api/admin/products/{id:guid}")]
    public async Task<ActionResult> Delete(Guid id){
        var product = await _unitOfWork.ProductRepository.GetByIdAsync(id);
        if(product == null){
            return NotFound("Id not Found");
        }

        product.SetActive(false);
        await _unitOfWork.ProductRepository.Update(product);
        await _unitOfWork.CommitAsync();
        return Ok(product);
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    [HttpPatch("~/api/admin/products/{id:guid}/activate")]
    public async Task<ActionResult> Activate(Guid id)
    {
        var product = await _unitOfWork.ProductRepository.GetByIdAsync(id);
        if (product == null)
        {
            return NotFound("Product not found");
        }

        product.SetActive(true);
        await _unitOfWork.ProductRepository.Update(product);
        await _unitOfWork.CommitAsync();
        return Ok(product);
    }

}