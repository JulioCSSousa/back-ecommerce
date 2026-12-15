
public class ProductService : IProductService
{
    private readonly IProductRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public ProductService(IProductRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task Create(Product product)
    {
        if(product == null){
        throw new ArgumentNullException("Product not found");
        }
        await _repository.Create(product);
        await _unitOfWork.CommitAsync();
    }

    public async Task Delete(Product product)
    {
        if (product == null){
            throw new ArgumentNullException("Product not found");
        }
        await _repository.Delete(product);
        await _unitOfWork.CommitAsync();
    }

    public async Task<IEnumerable<Product>> GetAsync(string? txt)
    {
        return await _repository.GetAsync(txt);
    }

    public async Task<Product> GetByIdAsync(Guid id)
    {
        return await _repository.GetByIdAsync(id);
    }
    public async Task<IEnumerable<Product>> GetByCategoryAsync(string? category)
    {
        return await _repository.GetByCategory(category);
    }

    public  async Task Update(Product product)
    {
        if( product == null){
            throw new NullReferenceException();
        }
        await _repository.Update(product);
        await _unitOfWork.CommitAsync();
    }
}