using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.IO;
using Dapper;

namespace Survey.Core
{
    // DTOs
    public class UserDTO
    {
        public int user_id { get; set; }
        public string username { get; set; }
        public string firstname { get; set; }
        public string lastname { get; set; }
        public string email { get; set; }
        public string phone { get; set; }
        public string password { get; set; }
        public bool tnc { get; set; }
        public string code { get; set; }
        public bool confirmed { get; set; }
        public DateTime? created_at { get; set; }
        public DateTime? deleted_at { get; set; }
    }

    public class AjaxResults
    {
        public string code { get; set; }
        public string title { get; set; }
        public string message { get; set; }
        public string email { get; set; }
    }

    public class LoginRequest
    {
        public string username { get; set; }
        public string password { get; set; }
    }

    public class RegisterRequest
    {
        public string firstname { get; set; }
        public string lastname { get; set; }
        public string email { get; set; }
        public string phone { get; set; }
        public string password { get; set; }
        public bool tnc { get; set; }
    }

    public class ResetPasswordRequest
    {
        public string email { get; set; }
    }

    public class ConfirmResetRequest
    {
        public string email { get; set; }
        public string code { get; set; }
        public string newPassword { get; set; }
    }

    // Data Layer
    public class UserDataLayer
    {
        private static string ConnectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ToString();

        private static SqlConnection GetOpenConnection(bool mars = false)
        {
            var cs = ConnectionString;
            if (mars)
            {
                var scsb = new SqlConnectionStringBuilder(cs)
                {
                    MultipleActiveResultSets = true
                };
                cs = scsb.ConnectionString;
            }

            var connection = new SqlConnection(cs);
            connection.Open();
            return connection;
        }

        #region Password Hashing

        /// <summary>
        /// Hash password using SHA256 with salt
        /// </summary>
        private static string HashPassword(string password)
        {
            using (var sha256 = SHA256.Create())
            {
                // Add a salt for better security - now from config
                string salt = ConfigurationManager.AppSettings["PasswordSalt"] ?? "DefaultFallbackSalt2025";
                var saltedPassword = password + salt;
                var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(saltedPassword));
                return Convert.ToBase64String(bytes);
            }
        }

        /// <summary>
        /// Generate random verification code
        /// </summary>
        private static string GenerateVerificationCode()
        {
            var random = new Random();
            return random.Next(100000, 999999).ToString(); // 6-digit code
        }

        #endregion

        #region User Login

        public static AjaxResults UserLogin(LoginRequest request)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    // Hash the password before comparing
                    string hashedPassword = HashPassword(request.password);

                    var user = cn.QueryFirstOrDefault<UserDTO>(
                        @"SELECT * FROM tbl_user 
                          WHERE username = @username 
                          AND password = @password 
                          AND deleted_at IS NULL 
                          AND confirmed = 1",
                        new { username = request.username, password = hashedPassword }
                    );

                    if (user == null)
                    {
                        result.code = "0";
                        result.title = "Login Failed";
                        result.message = "Invalid username or password";

                        // Log failed attempt
                        LogAudit(0, "Login Failed", $"User {request.username} failed to login");
                    }
                    else
                    {
                        result.code = "1";
                        result.title = "Login Successful";
                        result.message = $"Welcome back, {user.firstname}!";
                        result.email = user.email;

                        // Set authentication cookie
                        System.Web.Security.FormsAuthentication.SetAuthCookie(user.username, true);

                        // Log successful login
                        LogAudit(user.user_id, "User Login", $"User {user.username} successfully logged in");
                    }
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.title = "Error";
                    result.message = "An error occurred during login. Please try again.";
                    LogError("UserLogin", err.Message);
                }
            }

            return result;
        }

        #endregion

        #region User Registration

        public static AjaxResults UserRegister(RegisterRequest request)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    // Validate input
                    if (string.IsNullOrWhiteSpace(request.email) || !IsValidEmail(request.email))
                    {
                        result.code = "0";
                        result.message = "Please provide a valid email address";
                        return result;
                    }

                    if (string.IsNullOrWhiteSpace(request.password) || request.password.Length < 6)
                    {
                        result.code = "0";
                        result.message = "Password must be at least 6 characters long";
                        return result;
                    }

                    if (!request.tnc)
                    {
                        result.code = "0";
                        result.message = "You must accept the terms and conditions";
                        return result;
                    }

                    // Check if user already exists
                    var existingUser = cn.QueryFirstOrDefault<UserDTO>(
                        "SELECT * FROM tbl_user WHERE email = @email AND deleted_at IS NULL",
                        new { email = request.email }
                    );

                    if (existingUser != null)
                    {
                        result.code = "0";
                        result.title = "Registration Failed";
                        result.message = "Email address already exists";

                        LogAudit(0, "Registration Failed", $"User {request.email} already exists");
                        return result;
                    }

                    // Generate verification code
                    string verificationCode = GenerateVerificationCode();

                    // Hash password
                    string hashedPassword = HashPassword(request.password);

                    // Insert new user
                    cn.Execute(
                        @"INSERT INTO tbl_user (username, firstname, lastname, email, phone, password, tnc, code, confirmed, created_at)
                          VALUES (@username, @firstname, @lastname, @email, @phone, @password, @tnc, @code, 0, GETDATE())",
                        new
                        {
                            username = request.email,
                            firstname = request.firstname,
                            lastname = request.lastname,
                            email = request.email,
                            phone = request.phone,
                            password = hashedPassword,
                            tnc = request.tnc,
                            code = verificationCode
                        }
                    );

                    // Send verification email
                    bool emailSent = SendVerificationEmail(request.firstname, request.email, verificationCode);

                    result.code = "1";
                    result.title = "Registration Successful";
                    result.email = request.email;
                    result.message = emailSent
                        ? $"Registration completed! A verification code has been sent to {request.email}"
                        : "Registration completed, but verification email could not be sent. Please contact support.";

                    // Log successful registration
                    LogAudit(0, "User Registered", $"User {request.email} registered with code {verificationCode}");
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.title = "Error";
                    result.message = "Something went wrong. Please try again.";
                    LogError("UserRegister", err.Message);
                }
            }

            return result;
        }

        #endregion

        #region Email Verification

        public static AjaxResults VerifyEmail(string email, string code)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    var user = cn.QueryFirstOrDefault<UserDTO>(
                        @"SELECT * FROM tbl_user 
                          WHERE email = @email 
                          AND code = @code 
                          AND deleted_at IS NULL",
                        new { email, code }
                    );

                    if (user == null)
                    {
                        result.code = "0";
                        result.title = "Verification Failed";
                        result.message = "Invalid verification code";
                        return result;
                    }

                    if (user.confirmed)
                    {
                        result.code = "0";
                        result.title = "Already Verified";
                        result.message = "This account is already verified";
                        return result;
                    }

                    // Update user as confirmed
                    cn.Execute(
                        "UPDATE tbl_user SET confirmed = 1, code = NULL WHERE email = @email",
                        new { email }
                    );

                    result.code = "1";
                    result.title = "Verification Successful";
                    result.message = "Your email has been verified. You can now log in.";

                    LogAudit(user.user_id, "Email Verified", $"User {email} verified their email");
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.title = "Error";
                    result.message = "An error occurred during verification";
                    LogError("VerifyEmail", err.Message);
                }
            }

            return result;
        }

        public static AjaxResults ResendVerificationCode(string email)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    var user = cn.QueryFirstOrDefault<UserDTO>(
                        "SELECT * FROM tbl_user WHERE email = @email AND deleted_at IS NULL",
                        new { email }
                    );

                    if (user == null)
                    {
                        result.code = "0";
                        result.message = "User not found";
                        return result;
                    }

                    if (user.confirmed)
                    {
                        result.code = "0";
                        result.message = "Account already verified";
                        return result;
                    }

                    // Generate new code
                    string newCode = GenerateVerificationCode();

                    // Update code
                    cn.Execute(
                        "UPDATE tbl_user SET code = @code WHERE email = @email",
                        new { code = newCode, email }
                    );

                    // Send email
                    bool emailSent = SendVerificationEmail(user.firstname, email, newCode);

                    result.code = emailSent ? "1" : "0";
                    result.title = emailSent ? "Code Sent" : "Error";
                    result.message = emailSent
                        ? "A new verification code has been sent to your email"
                        : "Failed to send verification email";
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.message = "An error occurred";
                    LogError("ResendVerificationCode", err.Message);
                }
            }

            return result;
        }

        #endregion

        #region Password Reset

        public static AjaxResults RequestPasswordReset(string email)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    var user = cn.QueryFirstOrDefault<UserDTO>(
                        "SELECT * FROM tbl_user WHERE email = @email AND deleted_at IS NULL",
                        new { email }
                    );

                    if (user == null)
                    {
                        // Don't reveal if user exists for security
                        result.code = "1";
                        result.title = "Reset Requested";
                        result.message = "If an account exists with this email, a reset code has been sent";
                        return result;
                    }

                    // Generate reset code
                    string resetCode = GenerateVerificationCode();

                    // Update user with reset code
                    cn.Execute(
                        "UPDATE tbl_user SET code = @code WHERE email = @email",
                        new { code = resetCode, email }
                    );

                    // Send reset email
                    bool emailSent = SendPasswordResetEmail(user.firstname, email, resetCode);

                    result.code = "1";
                    result.title = "Reset Requested";
                    result.message = "If an account exists with this email, a reset code has been sent";

                    LogAudit(user.user_id, "Password Reset Requested", $"User {email} requested password reset");
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.title = "Error";
                    result.message = "An error occurred. Please try again.";
                    LogError("RequestPasswordReset", err.Message);
                }
            }

            return result;
        }

        public static AjaxResults ResetPassword(string email, string code, string newPassword)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    // Validate new password
                    if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
                    {
                        result.code = "0";
                        result.message = "Password must be at least 6 characters long";
                        return result;
                    }

                    var user = cn.QueryFirstOrDefault<UserDTO>(
                        @"SELECT * FROM tbl_user 
                          WHERE email = @email 
                          AND code = @code 
                          AND deleted_at IS NULL",
                        new { email, code }
                    );

                    if (user == null)
                    {
                        result.code = "0";
                        result.title = "Reset Failed";
                        result.message = "Invalid reset code or email";
                        return result;
                    }

                    // Hash new password
                    string hashedPassword = HashPassword(newPassword);

                    // Update password and clear code
                    cn.Execute(
                        "UPDATE tbl_user SET password = @password, code = NULL WHERE email = @email",
                        new { password = hashedPassword, email }
                    );

                    result.code = "1";
                    result.title = "Password Reset Successful";
                    result.message = "Your password has been reset. You can now log in with your new password.";

                    LogAudit(user.user_id, "Password Reset", $"User {email} reset their password");
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.title = "Error";
                    result.message = "An error occurred during password reset";
                    LogError("ResetPassword", err.Message);
                }
            }

            return result;
        }

        #endregion

        #region Email Sending

        private static bool SendVerificationEmail(string name, string email, string code)
        {
            try
            {
                string subject = "Email Verification Code";
                string body = GetEmailTemplate("send_code.html", name, code);
                return SendEmail(email, subject, body);
            }
            catch (Exception err)
            {
                LogError("SendVerificationEmail", err.Message);
                return false;
            }
        }

        private static bool SendPasswordResetEmail(string name, string email, string code)
        {
            try
            {
                string subject = "Password Reset Code";
                string body = GetEmailTemplate("reset_password.html", name, code);
                return SendEmail(email, subject, body);
            }
            catch (Exception err)
            {
                LogError("SendPasswordResetEmail", err.Message);
                return false;
            }
        }

        private static bool SendEmail(string toEmail, string subject, string body)
        {
            try
            {
                using (MailMessage mail = new MailMessage())
                {
                    mail.From = new MailAddress("support@teloleads.co.za");
                    mail.To.Add(toEmail);
                    mail.Subject = subject;
                    mail.Body = body;
                    mail.IsBodyHtml = true;

                    string smtpHost = ConfigurationManager.AppSettings["SmtpHost"];
                    int smtpPort = int.Parse(ConfigurationManager.AppSettings["SmtpPort"] ?? "587");
                    string smtpUser = ConfigurationManager.AppSettings["SmtpUser"];
                    string smtpPass = ConfigurationManager.AppSettings["SmtpPass"];

                    using (SmtpClient smtp = new SmtpClient(smtpHost, smtpPort))
                    {
                        smtp.UseDefaultCredentials = false;
                        smtp.Credentials = new NetworkCredential(smtpUser, smtpPass);
                        smtp.DeliveryMethod = SmtpDeliveryMethod.Network;
                        smtp.EnableSsl = false;
                        smtp.Send(mail);
                    }
                }
                return true;
            }
            catch (Exception err)
            {
                LogError("SendEmail", err.Message);
                return false;
            }
        }

        private static string GetEmailTemplate(string templateName, string name, string code)
        {
            try
            {
                string templatePath = System.Web.HttpContext.Current.Server.MapPath($"/Templates/{templateName}");

                if (!File.Exists(templatePath))
                {
                    // Fallback template if file doesn't exist
                    return $@"
                        <html>
                        <body>
                            <h2>Hello {name},</h2>
                            <p>Your verification code is: <strong>{code}</strong></p>
                            <p>Please use this code to complete your request.</p>
                            <br>
                            <p>Best regards,<br>TeloLeads Team</p>
                        </body>
                        </html>";
                }

                string content = File.ReadAllText(templatePath);
                content = content.Replace("##name##", name);
                content = content.Replace("##code##", code);
                return content;
            }
            catch
            {
                // Fallback if template reading fails
                return $@"
                    <html>
                    <body>
                        <h2>Hello {name},</h2>
                        <p>Your verification code is: <strong>{code}</strong></p>
                        <br>
                        <p>Best regards,<br>TeloLeads Team</p>
                    </body>
                    </html>";
            }
        }

        #endregion

        #region Helper Methods

        private static bool IsValidEmail(string email)
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                return addr.Address == email;
            }
            catch
            {
                return false;
            }
        }

        private static void LogAudit(int userId, string action, string message)
        {
            // Implement your audit logging here
            // Example: commonCore.AugitLog(userId, action, message);
            try
            {
                using (var cn = GetOpenConnection())
                {
                    cn.Execute(
                        @"INSERT INTO audit_log (user_id, action, message, created_at) 
                          VALUES (@userId, @action, @message, GETDATE())",
                        new { userId, action, message }
                    );
                }
            }
            catch
            {
                // Silent fail for logging
            }
        }

        private static void LogError(string method, string error)
        {
            // Implement your error logging here
            try
            {
                using (var cn = GetOpenConnection())
                {
                    cn.Execute(
                        @"INSERT INTO error_log (method, error_message, created_at) 
                          VALUES (@method, @error, GETDATE())",
                        new { method, error }
                    );
                }
            }
            catch
            {
                // Silent fail for logging
            }
        }

        #endregion

        #region Get All Users (Admin)

        public static List<UserDTO> GetAllUsers()
        {
            var users = new List<UserDTO>();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    users = cn.Query<UserDTO>(
                        "SELECT * FROM tbl_user WHERE deleted_at IS NULL ORDER BY created_at DESC"
                    ).ToList();
                }
                catch (Exception err)
                {
                    LogError("GetAllUsers", err.Message);
                }
            }

            return users;
        }

        #endregion
    }
}