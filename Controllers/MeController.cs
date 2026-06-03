using survey.Core;
using survey.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace survey.Controllers
{
    public class MeController : Controller
    {
        // GET: Me
        public ActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public JsonResult GetSurveyByToken(string token)
        {
            try
            {
                var result = meCore.GetSurveyByToken(token);

                return Json(new
                {
                    success = result.code == "1",
                    survey = result.survey,
                    alreadyCompleted = result.alreadyCompleted,
                    completedAt = result.completedAt,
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

        [HttpPost]
        public JsonResult SubmitSurvey(SurveySubmissionRequest request)
        {
            try
            {
                var result = meCore.SubmitSurvey(request);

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
                    message = "Error submitting survey: " + ex.Message
                });
            }
        }
    }
}