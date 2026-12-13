using System.Reflection;
using System.Security.Claims;
using EcommerceApi.Api.ApiModels.UserDto.Request;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SecurityTest
{
    public class SecurityTests
    {
        [Test]
        public void AdministrativeAccountRoutesRequireAdminRole()
        {
            var methods = typeof(AccountController).GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .Where(method => method.Name is "GetUsers" or "UpdateAdmin" or "Delete")
                .ToList();

            Assert.That(methods, Is.Not.Empty);

            foreach (var method in methods)
            {
                var authorize = method.GetCustomAttribute<AuthorizeAttribute>();
                Assert.That(authorize, Is.Not.Null, $"{method.Name} needs authorization.");
                Assert.That(authorize!.Roles, Does.Contain("Admin"), $"{method.Name} needs the Admin role.");
            }
        }

        [Test]
        public void PublicRegistrationDoesNotExposeAdminRole()
        {
            var register = typeof(AccountController).GetMethod("Register");
            Assert.That(register, Is.Not.Null);

            var methodAllowAnonymous = register!.GetCustomAttribute<AllowAnonymousAttribute>();
            Assert.That(methodAllowAnonymous, Is.Not.Null);

            var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "EcommerceApi.csproj")))
            {
                directory = directory.Parent;
            }

            Assert.That(directory, Is.Not.Null, "Repository root was not found.");

            var sourcePath = Path.Combine(directory!.FullName, "Api", "Controllers", "AccountController.cs");

            Assert.That(File.Exists(sourcePath), Is.True, "AccountController source was not found.");

            var source = File.ReadAllText(sourcePath);
            Assert.That(source, Does.Contain("AddToRoleAsync(user, \"Cliente\")"));
            Assert.That(source, Does.Not.Contain("AddToRoleAsync(user, \"Admin\")"));
        }

        [Test]
        public void PasswordRecoveryDoesNotRevealExistingAccounts()
        {
            var controller = new AccountController(null!, null!, null!);
            var result = controller.PasswordRecovery("unknown@example.com") as ObjectResult;

            Assert.That(result, Is.Not.Null);
            Assert.That(result!.StatusCode, Is.EqualTo(StatusCodes.Status501NotImplemented));
        }

        [Test]
        public void EfiAndAdministrativePixRoutesAreProtected()
        {
            var pixClass = typeof(PixController).GetCustomAttribute<AuthorizeAttribute>();
            Assert.That(pixClass, Is.Not.Null);

            var efiClass = typeof(EfiController).GetCustomAttribute<AuthorizeAttribute>();
            Assert.That(efiClass, Is.Not.Null);
            Assert.That(efiClass!.Roles, Does.Contain("Admin"));

            foreach (var methodName in new[] { "GetCharges", "CreateLoc", "GetLocs", "GetQrCode" })
            {
                var method = typeof(PixController).GetMethod(methodName);
                Assert.That(method, Is.Not.Null);

                var authorize = method!.GetCustomAttribute<AuthorizeAttribute>();
                Assert.That(authorize, Is.Not.Null, $"{methodName} needs authorization.");
                Assert.That(authorize!.Roles, Does.Contain("Admin"), $"{methodName} needs the Admin role.");
            }
        }

        [Test]
        public void ClientCannotUpdateAnotherUsersAccount()
        {
            var controller = new AccountController(null!, null!, null!)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                        {
                            new Claim(ClaimTypes.NameIdentifier, "user-a")
                        }, "Test"))
                    }
                }
            };

            var result = controller.UpdateClient("user-b", new UserUpdateRequestClientDto()).GetAwaiter().GetResult();

            Assert.That(result, Is.TypeOf<ForbidResult>());
        }

        [Test]
        public async Task InitialAdminConfigurationRequiresEmailAndPasswordTogether()
        {
            var program = typeof(AccountController).Assembly.GetType("EcommerceApi.Program");
            Assert.That(program, Is.Not.Null);

            var seedMethod = program!.GetMethod("SeedInitialAdminAsync",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(seedMethod, Is.Not.Null);

            var partialConfiguration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["InitialAdmin:Email"] = "admin@example.com"
                })
                .Build();

            var provider = new ServiceCollection().BuildServiceProvider();

            var task = (Task)seedMethod!.Invoke(null, new object[] { provider, partialConfiguration })!;

            Assert.ThrowsAsync<InvalidOperationException>(async () => await task);
        }
    }
}
