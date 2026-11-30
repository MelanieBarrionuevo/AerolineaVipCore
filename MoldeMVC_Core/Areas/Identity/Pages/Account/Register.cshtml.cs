// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Mvc.Rendering;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Areas.Identity.Pages.Account
{
    public class RegisterModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IUserStore<IdentityUser> _userStore;
        private readonly IUserEmailStore<IdentityUser> _emailStore;
        private readonly ILogger<RegisterModel> _logger;
        private readonly IEmailSender _emailSender;
        private readonly RoleManager<IdentityRole> _roleManager;

        public RegisterModel(
            RoleManager<IdentityRole> roleManager,
            UserManager<IdentityUser> userManager,
            IUserStore<IdentityUser> userStore,
            SignInManager<IdentityUser> signInManager,
            ILogger<RegisterModel> logger,
            IEmailSender emailSender)
        {
            _userManager = userManager;
            _userStore = userStore;
            _emailStore = GetEmailStore();
            _signInManager = signInManager;
            _logger = logger;
            _emailSender = emailSender;
            _roleManager = roleManager;
        }

        //******************** Seleccion de rol en el registro (entregable 9) ********************
        // Visitante: solo Pasajero (bloqueado). Superusuario: puede crear cuentas con cualquier rol.
        public SelectList Roles { get; set; }
        public bool EsSuperusuario => User.IsInRole(RolesSistema.Superusuario);
        //****************************************************************************************

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        [BindProperty]
        public InputModel Input { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public string ReturnUrl { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public IList<AuthenticationScheme> ExternalLogins { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public class InputModel
        {
            //******************** Datos personales (se guardan como claims del usuario) ******************
            [Required(ErrorMessage = "Los nombres son obligatorios.")]
            [StringLength(100, MinimumLength = 2, ErrorMessage = "Los nombres deben tener de {2} a {1} caracteres.")]
            [RegularExpression(@"^[A-Za-zÁÉÍÓÚÜÑáéíóúüñ ]+$", ErrorMessage = "Los nombres solo admiten letras y espacios.")]
            [Display(Name = "Nombres")]
            public string Nombres { get; set; }

            [Required(ErrorMessage = "Los apellidos son obligatorios.")]
            [StringLength(100, MinimumLength = 2, ErrorMessage = "Los apellidos deben tener de {2} a {1} caracteres.")]
            [RegularExpression(@"^[A-Za-zÁÉÍÓÚÜÑáéíóúüñ ]+$", ErrorMessage = "Los apellidos solo admiten letras y espacios.")]
            [Display(Name = "Apellidos")]
            public string Apellidos { get; set; }
            //*********************************************************************************************

            //******************** Campo para ingresar el nombre de usuario ******************
            [Required(ErrorMessage = "El nombre de usuario es obligatorio.")]
            [StringLength(50, MinimumLength = 4, ErrorMessage = "El usuario debe tener de {2} a {1} caracteres.")]
            [RegularExpression(@"^[A-Za-z0-9._]+$", ErrorMessage = "El usuario solo admite letras, números, punto o guion bajo.")]
            [Display(Name = "Usuario")]
            public string UserName { get; set; }
            //******************************************************************************

            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Required(ErrorMessage = "El correo electrónico es obligatorio.")]
            [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
            [StringLength(256, ErrorMessage = "El correo admite máximo {1} caracteres.")]
            [Display(Name = "Correo electrónico")]
            public string Email { get; set; }

            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Required(ErrorMessage = "La contraseña es obligatoria.")]
            [StringLength(100, ErrorMessage = "La contraseña debe tener de {2} a {1} caracteres.", MinimumLength = 3)]
            [DataType(DataType.Password)]
            [Display(Name = "Contraseña")]
            public string Password { get; set; }

            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Required(ErrorMessage = "Confirme la contraseña.")]
            [DataType(DataType.Password)]
            [Display(Name = "Confirmar contraseña")]
            [Compare("Password", ErrorMessage = "Las contraseñas no coinciden.")]
            public string ConfirmPassword { get; set; }

            //******************** Rol (visitante: solo Pasajero) ********************
            [Display(Name = "Rol")]
            public string Rol { get; set; }

            // Se valida en OnPostAsync (servidor) y con la regla "debemarcar" de aerolinea.js (cliente)
            [Display(Name = "Acepto el aviso de privacidad y las condiciones")]
            public bool AceptaCondiciones { get; set; }
            //************************************************************************
        }


        public async Task OnGetAsync(string returnUrl = null)
        {
            ReturnUrl = returnUrl;
            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();
            await CargarRolesAsync();
        }

        // Lista de roles: el visitante solo ve Pasajero; el Superusuario ve todos
        private async Task CargarRolesAsync()
        {
            var roles = EsSuperusuario
                ? _roleManager.Roles.OrderBy(r => r.Name).Select(r => r.Name).ToList()
                : new List<string> { RolesSistema.Pasajero };
            Roles = new SelectList(roles, Input?.Rol ?? RolesSistema.Pasajero);
            await Task.CompletedTask;
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");
            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            //******************** Validacion del rol en el servidor ********************
            // Un visitante siempre queda como Pasajero: el rol que envie se ignora.
            // Nunca se acepta Superusuario ni Administrador desde el registro publico.
            var rolFinal = RolesSistema.Pasajero;
            if (EsSuperusuario && !string.IsNullOrWhiteSpace(Input.Rol))
            {
                if (await _roleManager.RoleExistsAsync(Input.Rol))
                {
                    rolFinal = Input.Rol;
                }
                else
                {
                    ModelState.AddModelError("Input.Rol", "Seleccione un rol válido.");
                }
            }

            // Debe aceptar el aviso de privacidad y las condiciones
            if (!Input.AceptaCondiciones)
            {
                ModelState.AddModelError("Input.AceptaCondiciones", "Debe aceptar el aviso de privacidad y las condiciones.");
            }

            // Usuario y correo unicos (el correo se valida aqui porque RequireUniqueEmail esta en false)
            if (!string.IsNullOrWhiteSpace(Input.UserName) && await _userManager.FindByNameAsync(Input.UserName.Trim()) != null)
            {
                ModelState.AddModelError("Input.UserName", "El nombre de usuario ya está registrado.");
            }
            if (!string.IsNullOrWhiteSpace(Input.Email) && await _userManager.FindByEmailAsync(Input.Email.Trim()) != null)
            {
                ModelState.AddModelError("Input.Email", "El correo electrónico ya está registrado.");
            }
            //***************************************************************************

            if (ModelState.IsValid)
            {
                var user = CreateUser();

                //await _userStore.SetUserNameAsync(user, Input.Email, CancellationToken.None);
                await _userStore.SetUserNameAsync(user, Input.UserName.Trim(), CancellationToken.None);
                await _emailStore.SetEmailAsync(user, Input.Email.Trim(), CancellationToken.None);
                var result = await _userManager.CreateAsync(user, Input.Password);

                if (result.Succeeded)
                {
                    _logger.LogInformation("User created a new account with password.");

                    try
                    {
                        //******************** Rol y datos personales ********************
                        await _userManager.AddToRoleAsync(user, rolFinal);
                        await _userManager.AddClaimsAsync(user, new[]
                        {
                            new Claim(ClaimTypes.GivenName, Input.Nombres.Trim()),
                            new Claim(ClaimTypes.Surname, Input.Apellidos.Trim())
                        });
                        //****************************************************************
                    }
                    catch (Exception ex)
                    {
                        // Si no se pudo asignar el rol, se elimina la cuenta para no dejarla a medias
                        _logger.LogError(ex, "No se pudo asignar el rol al usuario nuevo.");
                        await _userManager.DeleteAsync(user);
                        ModelState.AddModelError(string.Empty, "No se pudo crear la cuenta. Intente de nuevo.");
                        await CargarRolesAsync();
                        return Page();
                    }

                    // El Superusuario crea la cuenta y se queda con su propia sesion
                    if (EsSuperusuario)
                    {
                        TempData["Mensaje"] = "Cuenta de " + user.UserName + " creada con el rol " + rolFinal + ".";
                        return RedirectToAction("Index", "Usuario");
                    }

                    var userId = await _userManager.GetUserIdAsync(user);
                    var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                    code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
                    var callbackUrl = Url.Page(
                        "/Account/ConfirmEmail",
                        pageHandler: null,
                        values: new { area = "Identity", userId = userId, code = code, returnUrl = returnUrl },
                        protocol: Request.Scheme);

                    await _emailSender.SendEmailAsync(Input.Email, "Confirm your email",
                        $"Please confirm your account by <a href='{HtmlEncoder.Default.Encode(callbackUrl)}'>clicking here</a>.");

                    if (_userManager.Options.SignIn.RequireConfirmedAccount)
                    {
                        return RedirectToPage("RegisterConfirmation", new { email = Input.Email, returnUrl = returnUrl });
                    }
                    else
                    {
                        await _signInManager.SignInAsync(user, isPersistent: false);
                        TempData["Mensaje"] = "Cuenta creada correctamente. Bienvenido, " + Input.Nombres.Trim() + ".";
                        return LocalRedirect(returnUrl);
                    }
                }
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
            }

            // If we got this far, something failed, redisplay form
            await CargarRolesAsync();
            return Page();
        }

        private IdentityUser CreateUser()
        {
            try
            {
                return Activator.CreateInstance<IdentityUser>();
            }
            catch
            {
                throw new InvalidOperationException($"Can't create an instance of '{nameof(IdentityUser)}'. " +
                    $"Ensure that '{nameof(IdentityUser)}' is not an abstract class and has a parameterless constructor, or alternatively " +
                    $"override the register page in /Areas/Identity/Pages/Account/Register.cshtml");
            }
        }

        private IUserEmailStore<IdentityUser> GetEmailStore()
        {
            if (!_userManager.SupportsUserEmail)
            {
                throw new NotSupportedException("The default UI requires a user store with email support.");
            }
            return (IUserEmailStore<IdentityUser>)_userStore;
        }
    }
}