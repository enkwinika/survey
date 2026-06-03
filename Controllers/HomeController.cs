using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using Survey.Core;

namespace survey.Controllers
{
    public class HomeController : Controller
    {
        #region Views

        public ActionResult Index()
        {
            ViewBag.Title = "Home Page";
            return View();
        }

        public ActionResult Registration()
        {
            ViewBag.Title = "Registration Page";
            return View();
        }

        public ActionResult Login()
        {
            ViewBag.Title = "Login Page";
            return View();
        }

        public ActionResult ForgotPassword()
        {
            ViewBag.Title = "Forgot Password";
            return View();
        }

        public ActionResult ResetPassword()
        {
            ViewBag.Title = "Reset Password";
            return View();
        }

        public ActionResult VerifyEmail()
        {
            ViewBag.Title = "Verify Email";
            return View();
        }

        #endregion

        #region AJAX API Endpoints

        /// <summary>
        /// User Registration API
        /// POST: /Home/Register
        /// </summary>
        [HttpPost]
        public JsonResult Register(RegisterRequest model)
        {
            try
            {
                if (model == null)
                {
                    return Json(new AjaxResults
                    {
                        code = "0",
                        title = "Error",
                        message = "Invalid request data"
                    });
                }

                var result = UserDataLayer.UserRegister(model);
                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new AjaxResults
                {
                    code = "0",
                    title = "Error",
                    message = "An unexpected error occurred. Please try again."
                });
            }
        }

        /// <summary>
        /// User Login API
        /// POST: /Home/LoginUser
        /// </summary>
        [HttpPost]
        public JsonResult LoginUser(LoginRequest model)
        {
            try
            {
                if (model == null || string.IsNullOrWhiteSpace(model.username) || string.IsNullOrWhiteSpace(model.password))
                {
                    return Json(new AjaxResults
                    {
                        code = "0",
                        title = "Error",
                        message = "Username and password are required"
                    });
                }

                var result = UserDataLayer.UserLogin(model);
                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new AjaxResults
                {
                    code = "0",
                    title = "Error",
                    message = "An unexpected error occurred during login."
                });
            }
        }

        /// <summary>
        /// Verify Email with Code
        /// POST: /Home/VerifyEmailCode
        /// </summary>
        [HttpPost]
        public JsonResult VerifyEmailCode(string email, string code)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code))
                {
                    return Json(new AjaxResults
                    {
                        code = "0",
                        title = "Error",
                        message = "Email and verification code are required"
                    });
                }

                var result = UserDataLayer.VerifyEmail(email, code);
                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new AjaxResults
                {
                    code = "0",
                    title = "Error",
                    message = "An unexpected error occurred during verification."
                });
            }
        }

        /// <summary>
        /// Resend Verification Code
        /// POST: /Home/ResendCode
        /// </summary>
        [HttpPost]
        public JsonResult ResendCode(string email)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(email))
                {
                    return Json(new AjaxResults
                    {
                        code = "0",
                        title = "Error",
                        message = "Email is required"
                    });
                }

                var result = UserDataLayer.ResendVerificationCode(email);
                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new AjaxResults
                {
                    code = "0",
                    title = "Error",
                    message = "An unexpected error occurred."
                });
            }
        }

        /// <summary>
        /// Request Password Reset
        /// POST: /Home/ForgotPasswordRequest
        /// </summary>
        [HttpPost]
        public JsonResult ForgotPasswordRequest(string email)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(email))
                {
                    return Json(new AjaxResults
                    {
                        code = "0",
                        title = "Error",
                        message = "Email is required"
                    });
                }

                var result = UserDataLayer.RequestPasswordReset(email);
                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new AjaxResults
                {
                    code = "0",
                    title = "Error",
                    message = "An unexpected error occurred."
                });
            }
        }

        /// <summary>
        /// Reset Password with Code
        /// POST: /Home/ResetPasswordWithCode
        /// </summary>
        [HttpPost]
        public JsonResult ResetPasswordWithCode(string email, string code, string newPassword)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(newPassword))
                {
                    return Json(new AjaxResults
                    {
                        code = "0",
                        title = "Error",
                        message = "Email, code, and new password are required"
                    });
                }

                var result = UserDataLayer.ResetPassword(email, code, newPassword);
                return Json(result);
            }
            catch (Exception ex)
            {
                return Json(new AjaxResults
                {
                    code = "0",
                    title = "Error",
                    message = "An unexpected error occurred during password reset."
                });
            }
        }

        /// <summary>
        /// Logout User
        /// POST: /Home/Logout
        /// </summary>
        [HttpPost]
        public JsonResult Logout()
        {
            try
            {
                System.Web.Security.FormsAuthentication.SignOut();
                Session.Clear();
                Session.Abandon();

                return Json(new AjaxResults
                {
                    code = "1",
                    title = "Logged Out",
                    message = "You have been successfully logged out"
                });
            }
            catch (Exception ex)
            {
                return Json(new AjaxResults
                {
                    code = "0",
                    title = "Error",
                    message = "An error occurred during logout"
                });
            }
        }

        /// <summary>
        /// Check if user is authenticated
        /// GET: /Home/CheckAuth
        /// </summary>
        [HttpGet]
        public JsonResult CheckAuth()
        {
            try
            {
                bool isAuthenticated = User.Identity.IsAuthenticated;

                return Json(new
                {
                    code = "1",
                    isAuthenticated = isAuthenticated,
                    username = isAuthenticated ? User.Identity.Name : null
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    code = "0",
                    isAuthenticated = false,
                    message = "Error checking authentication"
                }, JsonRequestBehavior.AllowGet);
            }
        }

        #endregion

        #region Admin Endpoints (Protected)

        /// <summary>
        /// Get All Users (Admin Only)
        /// GET: /Home/GetAllUsers
        /// </summary>
        [HttpGet]
        [Authorize] // Add role-based authorization as needed: [Authorize(Roles = "Admin")]
        public JsonResult GetAllUsers()
        {
            try
            {
                var users = UserDataLayer.GetAllUsers();

                return Json(new
                {
                    code = "1",
                    data = users,
                    count = users.Count
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    code = "0",
                    message = "Error retrieving users"
                }, JsonRequestBehavior.AllowGet);
            }
        }

        #endregion
    }
}