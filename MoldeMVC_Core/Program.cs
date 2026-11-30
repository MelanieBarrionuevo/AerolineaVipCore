using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Data;
using System.Globalization;
using MoldeMVC_Core.Utilitarios.Roles;
using MoldeMVC_Core.Utilitarios.Services;


//agregar nuevos *****************************************
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MoldeMVC_Core.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();


// MongoDB: datos de la aerolinea
// PATRON SINGLETON solo donde hace falta: el MongoClient es seguro entre hilos y mantiene
// el pool de conexiones, por eso se crea UNA sola vez para toda la aplicacion.
// La base y el contexto (con un IMongoCollection por coleccion) son Scoped: uno por peticion.
builder.Services.Configure<MongoDbSettings>(
    builder.Configuration.GetSection("MongoDb"));

builder.Services.AddSingleton<IMongoClient>(sp =>
{
    var settings = sp.GetRequiredService<IOptions<MongoDbSettings>>().Value;
    return new MongoClient(settings.ConnectionString);
});

builder.Services.AddScoped(sp =>
{
    var settings = sp.GetRequiredService<IOptions<MongoDbSettings>>().Value;
    var client = sp.GetRequiredService<IMongoClient>();
    return client.GetDatabase(settings.DatabaseName);
});

builder.Services.AddScoped<AerolineaMongoContext>();

// Cultura de Ecuador con punto decimal: 450.00 se lee igual en el formulario y en el servidor
var cultura = new CultureInfo("es-EC");
cultura.NumberFormat.NumberDecimalSeparator = ".";
cultura.NumberFormat.NumberGroupSeparator = ",";
cultura.NumberFormat.CurrencyDecimalSeparator = ".";
cultura.NumberFormat.CurrencyGroupSeparator = ",";
CultureInfo.DefaultThreadCurrentCulture = cultura;
CultureInfo.DefaultThreadCurrentUICulture = cultura;

//builder.Services.AddDefaultIdentity<IdentityUser>(options => options.SignIn.RequireConfirmedAccount = true)
//    .AddEntityFrameworkStores<ApplicationDbContext>();
//******************** Configurar la autenticación *********************************
builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    // Desactivar los requisitos de la contraseña
    options.Password.RequireDigit = false; // No requiere dígitos
    options.Password.RequireLowercase = false; // No requiere minúsculas
    options.Password.RequireUppercase = false; // No requiere mayúsculas
    options.Password.RequireNonAlphanumeric = false; // No requiere caracteres especiales
    options.Password.RequiredLength = 3; // Longitud mínima de 3 caracteres

    // No requerimos la confirmación de cuenta para iniciar sesión
    options.SignIn.RequireConfirmedAccount = false;

    // Configuramos la validación de correo
    options.User.RequireUniqueEmail = false;
})
.AddRoles<IdentityRole>() // Habilita los roles (AspNetRoles, AspNetUserRoles y AspNetRoleClaims)
.AddEntityFrameworkStores<ApplicationDbContext>();

// Servicio que valida los permisos (claims "Permission") de cada rol
builder.Services.AddScoped<ServicioPermisos>();

// Servicio del formulario de busqueda de vuelos (pagina de inicio y pantalla 5)
builder.Services.AddScoped<ServicioBusqueda>();

// Servicio del recorrido del cliente: seleccion en la sesion, reserva, pago y cancelacion
builder.Services.AddScoped<ServicioViaje>();


//*******************************************************************************
//builder.Services.AddControllersWithViews();
// Solo son obligatorios los campos marcados con [Required] en los Metadata Types (clases Partial_)
builder.Services.AddControllersWithViews(options =>
{
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;

    // Mensajes del enlace de datos en espanol (por ejemplo, un numero vacio o con letras)
    var mensajes = options.ModelBindingMessageProvider;
    mensajes.SetValueMustNotBeNullAccessor(campo => $"El campo {campo} es obligatorio.");
    mensajes.SetAttemptedValueIsInvalidAccessor((valor, campo) => $"El valor '{valor}' no es válido para {campo}.");
    mensajes.SetValueIsInvalidAccessor(valor => $"El valor '{valor}' no es válido.");
    mensajes.SetValueMustBeANumberAccessor(campo => $"El campo {campo} debe ser un número.");
    mensajes.SetMissingBindRequiredValueAccessor(campo => $"Falta el valor del campo {campo}.");
    mensajes.SetMissingKeyOrValueAccessor(() => "Falta un valor.");
    mensajes.SetUnknownValueIsInvalidAccessor(campo => $"El valor no es válido para {campo}.");
    mensajes.SetNonPropertyAttemptedValueIsInvalidAccessor(valor => $"El valor '{valor}' no es válido.");
    mensajes.SetNonPropertyUnknownValueIsInvalidAccessor(() => "El valor no es válido.");
    mensajes.SetNonPropertyValueMustBeANumberAccessor(() => "El campo debe ser un número.");
});

//******************** Sesiones (guia de Sesiones, Parte I) ********************
// Memoria donde se guardan los datos de la sesion y acceso al HttpContext desde las vistas
builder.Services.AddDistributedMemoryCache();
builder.Services.AddHttpContextAccessor();

// Configurar la sesion para mantener el estado del usuario
builder.Services.AddSession(options =>
{
    // Configurar la sesion para un lapso de tiempo de 30 minutos
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
//********************************************************************************


var app = builder.Build();
app.UseSession();

//************** Aplicar Migraciones Automáticamente **********************
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        context.Database.Migrate(); // Aplica las migraciones pendientes
    }
    catch (Exception ex)
    {
        // Registra errores en el log en caso de que falle
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while migrating the database.");
    }

    // Crea los roles, los usuarios iniciales y los permisos predeterminados
    await RolesUsuarios.InitializeRoles(services);
}
//***********************************************************************



// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();