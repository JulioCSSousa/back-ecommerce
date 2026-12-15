namespace EcommerceApi.Api.ApiModels.UserDto.Response
{
    public class UserGetAll
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public string Role { get; set; }
    }

    public class UserPagedResultDto
    {
        public List<UserGetAll> Itens { get; set; } = new();
        public int Total { get; set; }
        public int Page { get; set; }
        public int Len { get; set; }
        public int TotalPages => Len == 0 ? 0 : (int)Math.Ceiling((double)Total / Len);
    }
}
