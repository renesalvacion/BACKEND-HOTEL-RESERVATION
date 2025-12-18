using CRUD.Data;
using CRUD.Hubs;
using CRUD.Hubs;
using CRUD.Model;
using CRUD.Services;
using CRUD.Services.FileValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;


var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    WebRootPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
});

// =====================
//  JWT Configuration
// =====================
var jwtSettings = builder.Configuration.GetSection("Jwt");
var key = Encoding.UTF8.GetBytes(jwtSettings["Key"]);

// =====================
//  Add Services
// =====================
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Database
builder.Services.AddDbContext<CrudDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
);

// CORS
builder.Services.AddCors(options =>
{

    options.AddPolicy("AllowSpecificOrigins", policy =>
    {
        policy.WithOrigins("http://10.0.13.21:3000", "http://10.0.13.21:3001", "http://localhost:3000", "http://10.0.13.38/frontend", "http://localhost/frontend")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.AddDataProtection()
    .SetApplicationName("MyAppUniqueName")
    .PersistKeysToFileSystem(new DirectoryInfo(@"C:\keys"));


// Session
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.None;
    options.Cookie.SecurePolicy = CookieSecurePolicy.None;
});

// =====================
//  JWT Authentication
// =====================
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        RoleClaimType = ClaimTypes.Role,
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,

        ValidIssuer = jwtSettings["Issuer"],
        ValidAudience = jwtSettings["Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(key)
    };
});

builder.Services.AddSignalR();



// Authorization should come AFTER authentication
builder.Services.AddAuthorization();

// Password hasher
builder.Services.AddScoped<PasswordHasher<Crud>>();

// Application Services
builder.Services.AddScoped<ICrudServices, CrudServices>();
builder.Services.AddScoped<IFileValidationServices, FileValidationServices>();
builder.Services.AddScoped<IAppointmentServices, AppointmentServices>();
builder.Services.AddScoped<IRoomCatalogServices, RoomCatalogServices>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddSingleton<JwtService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<INotificationService, NotificationService>();

builder.Services.AddScoped<IWebSocketService, WebSocketService>();


var app = builder.Build();


app.Map("/ws", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    var token = context.Request.Query["token"].ToString();
    var socket = await context.WebSockets.AcceptWebSocketAsync();

    var wsService = context.RequestServices.GetRequiredService<IWebSocketService>();
    await wsService.HandleWebSocketAsync(socket, token);
});


// Serve static files with .avif support
var provider = new FileExtensionContentTypeProvider();
provider.Mappings[".avif"] = "image/avif";

// Enable developer exception page in development
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

// Add this line **before UseRouting / MapControllers**
app.UsePathBase("/backend");  // <-- tell ASP.NET Core your app is under /backend

app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = provider
});

// =====================
//  Middleware Pipeline
// =====================

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("AllowSpecificOrigins");

app.UseSession();

app.UseAuthentication();   // MUST come before UseAuthorization()
app.UseAuthorization();



// Enable WebSockets
var webSocketOptions = new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(120),
    ReceiveBufferSize = 4 * 1024
};
app.UseWebSockets(webSocketOptions);

app.MapControllers(); // this implicitly adds UseRouting() and endpoints
app.MapHub<NotificationHub>("/hubs/notifications");
app.Run();
