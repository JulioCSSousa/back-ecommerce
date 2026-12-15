using EcommerceApi.Models.Dto.Products.Request;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
    [HttpPost("~/api/admin/products")]
    public async Task<ActionResult> Create(ProductCreateRequestDto model){
        if (model == null){
            return NotFound();
    };
        if (String.IsNullOrEmpty(model.Name))
        {
            return BadRequest("O nome é requerido");
        }

        if (model.Price < 0)
        {
            return BadRequest("O preço precisa ser maior ou igual a zero");
        }


        var product = new Product(
        model.Name,
        model.Description,
        model.Price,
        model.ImageUrl,
        model.Category,
        model.Stock,
        model.IsActive
        );
        product.SetSaleType(model.SaleType);
        product.SetAffiliateLink(model.AffiliateLink);

        await _unitOfWork.ProductRepository.Create(product);
        await _unitOfWork.CommitAsync();
        return Ok(product);

    }

    [HttpGet]
    public async Task<ActionResult> GetAsync(
        [FromQuery] string? txt = null,
        [FromQuery] int page = 1,
        [FromQuery] int len = 12)
    {
        var products = await _unitOfWork.ProductRepository.GetAsync(txt);
        return Ok(await PaginateProductsAsync(products, page, len));
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    [HttpGet("~/api/admin/products")]
    public async Task<ActionResult> GetAllForAdminAsync(
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] int page = 1,
        [FromQuery] int len = 12)
    {
        var products = await _unitOfWork.ProductRepository.GetAllAsync();

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            products = products.Where(product => product.Name.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            string categoryFilter = category.Trim();
            products = products.Where(product => product.Category == categoryFilter);
        }

        return Ok(await PaginateProductsAsync(products, page, len));
    }

    [HttpGet("categories/")]
    public async Task<ActionResult> GetByCategoryAsync(
        [FromQuery] string? txt,
        [FromQuery] int page = 1,
        [FromQuery] int len = 12)
    {
        var products = await _unitOfWork.ProductRepository.GetByCategory(txt);
        return Ok(await PaginateProductsAsync(products, page, len));
    }

    [HttpGet("id")]
    public async Task<ActionResult> GetByIdAsync(Guid id){
        if (id == Guid.Empty)
        {
            return BadRequest("Id inválido");
        }

        var product = await _unitOfWork.ProductRepository.GetByIdAsync(id);
        if(product == null || !product.IsActive){
            return NotFound("O Id não existe ou se encontra sem estoque");
        }
        var productDto = new ProductGetAllResponseDto{
            Id = product.Id,
            Name = product.Name,
            Price = product.Price,
            Stock = product.Stock,
            Description = product.Description,
            ImageUrl = product.ImageUrl,
            Category = product.Category,
            SaleType = product.SaleType,
            AffiliateLink = product.AffiliateLink,
            IsActive = product.IsActive
        };
        return Ok(productDto);
    }

    private static async Task<ProductPagedResultDto> PaginateProductsAsync(
        IQueryable<Product> products,
        int page,
        int len)
    {
        const int defaultPageSize = 12;
        const int maxPageSize = 50;

        page = Math.Max(page, 1);
        len = len < 1 ? defaultPageSize : Math.Min(len, maxPageSize);

        var total = await products.CountAsync();
        var skip = (int)Math.Min((long)(page - 1) * len, int.MaxValue);
        var items = await products
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .Skip(skip)
            .Take(len)
            .Select(product => new ProductGetAllResponseDto
            {
                Id = product.Id,
                Name = product.Name,
                Price = product.Price,
                Stock = product.Stock,
                Description = product.Description,
                ImageUrl = product.ImageUrl,
                Category = product.Category,
                SaleType = product.SaleType,
                AffiliateLink = product.AffiliateLink,
                IsActive = product.IsActive
            })
            .ToListAsync();

        return new ProductPagedResultDto
        {
            Itens = items,
            Total = total,
            Page = page,
            Len = len
        };
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
    [HttpPut("~/api/admin/products/{id:guid}")]
    public async Task<ActionResult> Update(Guid id, [FromBody] ProductUpdateRequestDto productDto){

        if (String.IsNullOrEmpty(id.ToString())){
            return BadRequest("O id não pode ser nulo");
        }
        var dbproduct = await _unitOfWork.ProductRepository.GetByIdAsync(id);
        if (dbproduct == null)
        {
            return NotFound("Produto não encontrado");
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
        if (productDto.Stock.HasValue)
        {
            try
            {
                dbproduct.SetStock(productDto.Stock.Value);
            }
            catch(ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        await _unitOfWork.ProductRepository.Update(dbproduct);
        await _unitOfWork.CommitAsync();
        return Ok(new ProductGetAllResponseDto
        {
            Id = dbproduct.Id,
            Name = dbproduct.Name,
            Price = dbproduct.Price,
            Description = dbproduct.Description,
            ImageUrl = dbproduct.ImageUrl,
            Category = dbproduct.Category,
            SaleType = dbproduct.SaleType,
            AffiliateLink = dbproduct.AffiliateLink,
            Stock = dbproduct.Stock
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
        if (product.Stock == 0)
        {
            return BadRequest("Não é possível ativar um produto sem estoque.");
        }

        product.SetActive(true);
        await _unitOfWork.ProductRepository.Update(product);
        await _unitOfWork.CommitAsync();
        return Ok(product);
    }

}