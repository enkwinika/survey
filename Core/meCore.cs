using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Linq;
using Dapper;
using survey.Models;

namespace survey.Core
{
    public class meCore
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

        public static AjaxResults GetSurveyByToken(string token)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection(true))
            {
                try
                {
                    // Get recipient by token
                    var recipient = cn.QueryFirstOrDefault<dynamic>(
                        @"SELECT 
                            sr.id,
                            sr.survey_id,
                            sr.completed,
                            sr.completed_at,
                            s.title,
                            s.description,
                            s.valid_from,
                            s.valid_to
                        FROM tbl_survey_recipient sr
                        INNER JOIN tbl_survey s ON sr.survey_id = s.id
                        WHERE sr.unique_token = @token AND s.deleted_at IS NULL",
                        new { token = token }
                    );

                    if (recipient == null)
                    {
                        result.code = "0";
                        result.message = "Invalid survey link";
                        return result;
                    }

                    // Check if already completed
                    recipient.completed = recipient.completed == null ? false : recipient.completed;
                    if (recipient.completed)
                    {
                        result.code = "1";
                        result.alreadyCompleted = true;
                        result.completedAt = recipient.completed_at;
                        result.message = "Survey already completed";
                        return result;
                    }

                    // Check validity dates
                    DateTime today = DateTime.Now.Date;
                    DateTime validFrom = ((DateTime)recipient.valid_from).Date;
                    DateTime validTo = ((DateTime)recipient.valid_to).Date;

                    if (today < validFrom)
                    {
                        result.code = "0";
                        result.message = "This survey has not started yet";
                        return result;
                    }

                    if (today > validTo)
                    {
                        result.code = "0";
                        result.message = "This survey has expired";
                        return result;
                    }

                    // Get survey questions
                    var questions = cn.Query<QuestionDTO>(
                        @"SELECT id, survey_id, question_text, question_type, is_required, created_at
                          FROM tbl_survey_question
                          WHERE survey_id = @surveyId
                          ORDER BY id",
                        new { surveyId = recipient.survey_id }
                    ).ToList();

                    // Get options for selection questions
                    foreach (var question in questions)
                    {
                        if (question.question_type == "selection")
                        {
                            question.options = cn.Query<string>(
                                @"SELECT option_text 
                                  FROM tbl_survey_option
                                  WHERE question_id = @questionId
                                  ORDER BY id",
                                new { questionId = question.id }
                            ).ToList();
                        }
                        else
                        {
                            question.options = new List<string>();
                        }
                    }

                    SurveyDTO survey = new SurveyDTO()
                    {
                        id = recipient.survey_id,
                        title = recipient.title,
                        description = recipient.description,
                        valid_from = recipient.valid_from,
                        valid_to = recipient.valid_to,
                        questions = questions
                    };

                    result.code = "1";
                    result.message = "Survey loaded successfully";
                    result.survey = survey;
                    result.alreadyCompleted = false;
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.message = "Failed to load survey";
                    adminCore.LogError("GetSurveyByToken", err.Message);
                }
            }

            return result;
        }

        public static AjaxResults SubmitSurvey(SurveySubmissionRequest request)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                using (var transaction = cn.BeginTransaction())
                {
                    try
                    {
                        // Get recipient by token
                        var recipient = cn.QueryFirstOrDefault<dynamic>(
                            "SELECT id, survey_id, completed FROM tbl_survey_recipient WHERE unique_token = @token",
                            new { token = request.Token },
                            transaction
                        );

                        if (recipient == null)
                        {
                            result.code = "0";
                            result.message = "Invalid survey link";
                            return result;
                        }

                        recipient.completed = recipient.completed == null ? false : recipient.completed;
                        if (recipient.completed)
                        {
                            result.code = "0";
                            result.message = "Survey already completed";
                            return result;
                        }

                        // Insert responses
                        foreach (var answer in request.Answers)
                        {
                            int questionId = int.Parse(answer.Key);
                            string answerText = answer.Value;

                            // Check if it's a selection question
                            var optionId = cn.QueryFirstOrDefault<int?>(
                                @"SELECT o.id 
                                  FROM tbl_survey_option o
                                  INNER JOIN tbl_survey_question q ON o.question_id = q.id
                                  WHERE q.id = @questionId AND o.option_text = @answerText",
                                new { questionId = questionId, answerText = answerText },
                                transaction
                            );

                            // Insert response
                            cn.Execute(
                                @"INSERT INTO tbl_survey_response (recipient_id, question_id, answer_text, option_id, created_at)
                                  VALUES (@recipientId, @questionId, @answerText, @optionId, GETDATE())",
                                new
                                {
                                    recipientId = recipient.id,
                                    questionId = questionId,
                                    answerText = answerText,
                                    optionId = optionId
                                },
                                transaction
                            );
                        }

                        // Mark as completed
                        cn.Execute(
                            @"UPDATE tbl_survey_recipient 
                              SET completed = 1, completed_at = GETDATE() 
                              WHERE id = @recipientId",
                            new { recipientId = recipient.id },
                            transaction
                        );

                        transaction.Commit();

                        result.code = "1";
                        result.message = "Survey submitted successfully";
                    }
                    catch (Exception err)
                    {
                        transaction.Rollback();
                        result.code = "0";
                        result.message = "Failed to submit survey";
                        adminCore.LogError("SubmitSurvey", err.Message);
                    }
                }
            }

            return result;
        }
    }
}