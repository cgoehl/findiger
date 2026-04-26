using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Findiger.Backend.Auth;

// courtesy of: https://www.c-sharpcorner.com/article/authentication-and-authorization-in-asp-net-core-web-api-with-json-web-tokens/
class AuthConfig
{
	private readonly IConfiguration Configuration;

	public AuthConfig(IConfiguration configuration)
	{
		Configuration = configuration;
	}

	public void Apply(IServiceCollection services)
	{
		services.AddControllers();

		// For Entity Framework  
		services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(Configuration.GetConnectionString("SqlServerDbCon")));

		// For Identity  
		services.AddIdentity<ApplicationUser, IdentityRole>(options =>
		{
			options.Password = new PasswordOptions
			{
				RequireDigit = false,
				RequireLowercase = false,
				RequireUppercase = false,
				RequireNonAlphanumeric = false,
				RequiredLength = 12,
			};
			options.SignIn.RequireConfirmedEmail = false;
		})
				.AddEntityFrameworkStores<ApplicationDbContext>()
				.AddDefaultTokenProviders();

		services.AddAuthentication(options =>
		{
			options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
			options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
			options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
		})
		.AddJwtBearer(options =>
		{
			options.SaveToken = true;
			options.RequireHttpsMetadata = false;
			options.TokenValidationParameters = new TokenValidationParameters()
			{
				ValidateIssuer = false,
				ValidateAudience = false,
				IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Configuration["JWT:Secret"]))
			};
		});
	}
}

public class ApplicationUser : IdentityUser
{
}

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
	public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
	{

	}
	protected override void OnModelCreating(ModelBuilder builder)
	{
		base.OnModelCreating(builder);
	}
}

public static class UserRoles
{
	public const string Admin = "Admin";
	public const string User = "User";
}

public class RegisterModel
{
	[Required(ErrorMessage = "User Name is required")]
	public string Username { get; set; }

	[EmailAddress]
	[Required(ErrorMessage = "Email is required")]
	public string Email { get; set; }

	[Required(ErrorMessage = "Password is required")]
	public string Password { get; set; }

}

public class LoginModel
{
	[Required(ErrorMessage = "User Name is required")]
	public string Username { get; set; }

	[Required(ErrorMessage = "Password is required")]
	public string Password { get; set; }
}

public class Response
{
	public string Status { get; set; }
	public string Message { get; set; }
}

[Route("api/[controller]")]
[ApiController]
public class AuthenticateController : ControllerBase
{
	private readonly UserManager<ApplicationUser> userManager;
	private readonly RoleManager<IdentityRole> roleManager;
	private readonly IConfiguration _configuration;

	public AuthenticateController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager, IConfiguration configuration)
	{
		this.userManager = userManager;
		this.roleManager = roleManager;
		_configuration = configuration;
	}

	[HttpPost]
	[Route("login")]
	public async Task<IActionResult> Login([FromBody] LoginModel model)
	{
		var user = await userManager.FindByNameAsync(model.Username);
		if (user != null && await userManager.CheckPasswordAsync(user, model.Password))
		{
			var userRoles = await userManager.GetRolesAsync(user);

			var authClaims = new List<Claim>
								{
										new Claim(ClaimTypes.Name, user.UserName),
										new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
								};

			foreach (var userRole in userRoles)
			{
				authClaims.Add(new Claim(ClaimTypes.Role, userRole));
			}

			var authSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["JWT:Secret"]));

			var token = new JwtSecurityToken(
					issuer: _configuration["JWT:ValidIssuer"],
					audience: _configuration["JWT:ValidAudience"],
					expires: DateTime.Now.AddHours(3),
					claims: authClaims,
					signingCredentials: new SigningCredentials(authSigningKey, SecurityAlgorithms.HmacSha256)
					);

			return Ok(new
			{
				token = new JwtSecurityTokenHandler().WriteToken(token),
				expiration = token.ValidTo
			});
		}
		return Unauthorized();
	}

	[HttpPost]
	[Route("register")]
	public async Task<IActionResult> Register([FromBody] RegisterModel model)
	{
		var userExists = await userManager.FindByNameAsync(model.Username);
		if (userExists != null)
			return StatusCode(StatusCodes.Status500InternalServerError, new Response { Status = "Error", Message = "User already exists!" });

		ApplicationUser user = new ApplicationUser()
		{
			Email = model.Email,
			SecurityStamp = Guid.NewGuid().ToString(),
			UserName = model.Username
		};
		var result = await userManager.CreateAsync(user, model.Password);
		if (!result.Succeeded)
			return StatusCode(StatusCodes.Status500InternalServerError, new Response { Status = "Error", Message = "User creation failed! Please check user details and try again." });

		return Ok(new Response { Status = "Success", Message = "User created successfully!" });
	}

	[HttpPost]
	[Route("register-admin")]
	public async Task<IActionResult> RegisterAdmin([FromBody] RegisterModel model)
	{
		var userExists = await userManager.FindByNameAsync(model.Username);
		if (userExists != null)
			return StatusCode(StatusCodes.Status500InternalServerError, new Response { Status = "Error", Message = "User already exists!" });

		ApplicationUser user = new ApplicationUser()
		{
			Email = model.Email,
			SecurityStamp = Guid.NewGuid().ToString(),
			UserName = model.Username
		};
		var result = await userManager.CreateAsync(user, model.Password);
		if (!result.Succeeded)
			return StatusCode(StatusCodes.Status500InternalServerError, new Response { Status = "Error", Message = "User creation failed! Please check user details and try again." });

		if (!await roleManager.RoleExistsAsync(UserRoles.Admin))
			await roleManager.CreateAsync(new IdentityRole(UserRoles.Admin));
		if (!await roleManager.RoleExistsAsync(UserRoles.User))
			await roleManager.CreateAsync(new IdentityRole(UserRoles.User));

		if (await roleManager.RoleExistsAsync(UserRoles.Admin))
		{
			await userManager.AddToRoleAsync(user, UserRoles.Admin);
		}

		return Ok(new Response { Status = "Success", Message = "User created successfully!" });
	}
}

public interface IStartupTask
{
	Task Execute();
}

public class SeedUserTask : IStartupTask
{
	private readonly UserManager<ApplicationUser> _userManager;
	private readonly RoleManager<IdentityRole> _roleManager;
	private readonly ILogger _logger;

	public SeedUserTask(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager, ILogger<SeedUserTask> logger)
	{
		_userManager = userManager;
		_roleManager = roleManager;
		_logger = logger;
	}

	public async Task Execute()
	{
		await SeedAdminUser();
	}

	private async Task SeedAdminUser()
	{
		_logger.LogWarning(nameof(SeedAdminUser));
		// Ensure the Admin role exists
		if (!await _roleManager.RoleExistsAsync(UserRoles.Admin))
		{
			await _roleManager.CreateAsync(new IdentityRole(UserRoles.Admin));
		}

		// Check if the admin user already exists
		var adminUser = await _userManager.FindByNameAsync("admin");
		if (adminUser == null)
		{
			// Create the admin user
			var user = new ApplicationUser
			{
				UserName = "admin",
				Email = "admin@example.com",
				EmailConfirmed = true
			};

			var result = await _userManager.CreateAsync(user, "AdminPanama@667"); // Use a strong password
			if (result.Succeeded)
			{
				// Assign the Admin role to the user
				await _userManager.AddToRoleAsync(user, UserRoles.Admin);
			}
		}
	}
}