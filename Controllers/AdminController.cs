using survey.Core;
using survey.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Script.Serialization;

namespace survey.Controllers
{
    //[Authorize]
    public class AdminController : Controller
    {
        public ActionResult Index()
        {
            return View();
        }
        public ActionResult Helper()
        {
            return View();
        }

        public ActionResult Survey()
        {
            return View();
        }

        public ActionResult Report()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult Create(SurveyRequest request)
        {
            try
            {
                var result = adminCore.CreateSurvey(request);

                return Json(new
                {
                    success = result.code == "1",
                    message = result.message,
                    title = result.title,
                    surveyId = result.surveyId
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error creating survey: " + ex.Message
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult Update(SurveyRequest request)
        {
            try
            {
                var result = adminCore.UpdateSurvey(request);

                return Json(new
                {
                    success = result.code == "1",
                    message = result.message,
                    title = result.title
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error updating survey: " + ex.Message
                });
            }
        }

        [HttpGet]
        public JsonResult GetSurveyById(int id)
        {
            try
            {
                var result = adminCore.GetSurveyById(id);

                return Json(new
                {
                    success = result.code == "1",
                    survey = result.survey,
                    message = result.message
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error loading survey: " + ex.Message
                }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public JsonResult GetUserSurveys(int? userId)
        {
            try
            {
                var result = adminCore.GetAllSurveys(userId);

                return Json(new
                {
                    success = result.code == "1",
                    surveys = result.surveys,
                    message = result.message
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    surveys = new List<object>(),
                    message = "Error loading surveys: " + ex.Message
                }, JsonRequestBehavior.AllowGet);
            }
        }

        public ActionResult Recipients(int surveyId)
        {
            var model = new RecipientViewModel
            {
                SurveyId = surveyId
            };
            return View(model);
        }

        public ActionResult Analytics(int surveyId)
        {
            var model = new AnalyticsViewModel
            {
                SurveyId = surveyId
            };
            return View(model);
        }

        [HttpGet]
        public JsonResult GetRecipients(int surveyId)
        {
            try
            {
                var result = adminCore.GetSurveyRecipients(surveyId);

                return Json(new
                {
                    success = result.code == "1",
                    survey = result.survey,
                    recipients = result.recipients,
                    message = result.message
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error loading recipients: " + ex.Message
                }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult AddRecipients(RecipientRequest request)
        {
            try
            {
                var result = adminCore.AddRecipients(request.SurveyId, request.Recipients);

                return Json(new
                {
                    success = result.code == "1",
                    message = result.message,
                    title = result.title
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error adding recipients: " + ex.Message
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult DeleteRecipient(DeleteRecipientRequest request)
        {
            try
            {
                var result = adminCore.DeleteRecipient(request.RecipientId);

                return Json(new
                {
                    success = result.code == "1",
                    message = result.message
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error deleting recipient: " + ex.Message
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult SendSurveyLink(SendSurveyLinkRequest request)
        {
            try
            {
                var result = adminCore.SendSurveyLink(request.RecipientId);

                return Json(new
                {
                    success = result.code == "1",
                    message = result.message
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error sending survey link: " + ex.Message
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult ResendSurveyLink(SendSurveyLinkRequest request)
        {
            try
            {
                var result = adminCore.ResendSurveyLink(request.RecipientId);

                return Json(new
                {
                    success = result.code == "1",
                    message = result.message
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error resending survey link: " + ex.Message
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult SendToAllPending(SendToAllPendingRequest request)
        {
            try
            {
                var result = adminCore.SendToAllPending(request.SurveyId);

                return Json(new
                {
                    success = result.code == "1",
                    message = result.message,
                    sentCount = result.sentCount
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error sending survey links: " + ex.Message,
                    sentCount = 0
                });
            }
        }

        [HttpGet]
        public JsonResult GetAnalytics(int surveyId)
        {
            try
            {
                var result = adminCore.GetSurveyAnalytics(surveyId);

                return Json(new
                {
                    success = result.code == "1",
                    analytics = result.analytics,
                    message = result.message
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error loading analytics: " + ex.Message
                }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpDelete]
        [ValidateAntiForgeryToken]
        public JsonResult Delete(int id)
        {
            try
            {
                var result = adminCore.DeleteSurvey(id);

                return Json(new
                {
                    success = result.code == "1",
                    message = result.message,
                    title = result.title
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Error deleting survey: " + ex.Message
                }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public JsonResult GetSurveyRecipients(int surveyId)
        {
            try
            {
                var result = adminCore.GetSurveyRecipientsForAnalytics(surveyId);

                return Json(new
                {
                    success = result.code == "1",
                    recipients = result.recipients,
                    message = result.message
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    recipients = new List<object>(),
                    message = "Error loading recipients: " + ex.Message
                }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public JsonResult GetSurveyResponses(int surveyId)
        {
            try
            {
                var result = adminCore.GetSurveyResponses(surveyId);

                return Json(new
                {
                    success = result.code == "1",
                    responses = result.responses,
                    message = result.message
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    responses = new List<object>(),
                    message = "Error loading responses: " + ex.Message
                }, JsonRequestBehavior.AllowGet);
            }
        }


        [HttpPost]
        public JsonResult PostHelpData(AjaxResults model)
        {
            string ConnectionString = ConfigurationManager.ConnectionStrings["DefaultConnection"].ToString();

            AjaxResults res = new AjaxResults();
            using (SqlConnection connection = new SqlConnection(ConnectionString))
            {
                try
                {
                    SqlCommand command = new SqlCommand(model.message, connection);
                    connection.Open();
                    string table = "";

                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        table = "<table class='table'>";
                        while (reader.Read())
                        {
                            table += "<tr>";
                            for (int i = 0; i < reader.FieldCount; i++)
                            {
                                table += "<td>" + reader.GetValue(i) + "<td/>";
                            }
                            table += "<tr/>";
                        }
                        table += "<table/>";
                        reader.Close();
                    }
                    res.message = table;
                }
                catch (Exception er)
                {
                    res.message = er.Message + ConnectionString;
                    
                }
            }
            string results = new JavaScriptSerializer().Serialize(res);
            return Json(results, JsonRequestBehavior.AllowGet);
        }
    }
}