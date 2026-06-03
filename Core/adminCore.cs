using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Web;
using Dapper;
using survey.Models;

namespace survey.Core
{
    public class adminCore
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

        public static AjaxResults CreateSurvey(SurveyRequest request)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                using (var transaction = cn.BeginTransaction())
                {
                    try
                    {
                        // Validate input
                        if (string.IsNullOrWhiteSpace(request.Title))
                        {
                            result.code = "0";
                            result.message = "Survey title is required";
                            return result;
                        }

                        if (string.IsNullOrWhiteSpace(request.ValidFrom) || string.IsNullOrWhiteSpace(request.ValidTo))
                        {
                            result.code = "0";
                            result.message = "Valid from and valid to dates are required";
                            return result;
                        }

                        if (request.Questions == null || request.Questions.Count == 0)
                        {
                            result.code = "0";
                            result.message = "At least one question is required";
                            return result;
                        }

                        // Insert survey
                        var surveyId = cn.ExecuteScalar<int>(
                            @"INSERT INTO tbl_survey (title, description, valid_from, valid_to, created_at, status)
                              VALUES (@title, @description, @validFrom, @validTo, GETDATE(), 1);
                              SELECT CAST(SCOPE_IDENTITY() as int);",
                            new
                            {
                                title = request.Title,
                                description = request.Description,
                                validFrom = request.ValidFrom,
                                validTo = request.ValidTo
                            },
                            transaction
                        );

                        // Insert questions
                        foreach (var question in request.Questions)
                        {
                            if (string.IsNullOrWhiteSpace(question.Text))
                            {
                                transaction.Rollback();
                                result.code = "0";
                                result.message = "All questions must have text";
                                return result;
                            }

                            var questionId = cn.ExecuteScalar<int>(
                                @"INSERT INTO tbl_survey_question (survey_id, question_text, question_type, is_required, created_at)
                                  VALUES (@surveyId, @text, @type, @required, GETDATE());
                                  SELECT CAST(SCOPE_IDENTITY() as int);",
                                new
                                {
                                    surveyId = surveyId,
                                    text = question.Text,
                                    type = question.Type,
                                    required = question.Required
                                },
                                transaction
                            );

                            // Insert options for selection type questions
                            if (question.Type == "selection" && question.Options != null && question.Options.Count > 0)
                            {
                                var validOptions = question.Options.Where(o => !string.IsNullOrWhiteSpace(o)).ToList();

                                if (validOptions.Count < 2)
                                {
                                    transaction.Rollback();
                                    result.code = "0";
                                    result.message = "Multiple choice questions must have at least 2 options";
                                    return result;
                                }

                                foreach (var option in validOptions)
                                {
                                    cn.Execute(
                                        @"INSERT INTO tbl_survey_option (question_id, option_text, created_at)
                                          VALUES (@questionId, @optionText, GETDATE())",
                                        new
                                        {
                                            questionId = questionId,
                                            optionText = option
                                        },
                                        transaction
                                    );
                                }
                            }
                        }

                        transaction.Commit();

                        result.code = "1";
                        result.title = "Success";
                        result.message = "Survey created successfully";
                        result.surveyId = surveyId.ToString();

                        LogAudit(0, "Survey Created", $"Survey '{request.Title}' (ID: {surveyId}) created successfully");
                    }
                    catch (Exception err)
                    {
                        transaction.Rollback();
                        result.code = "0";
                        result.title = "Error";
                        result.message = "Failed to create survey. Please try again.";
                        LogError("CreateSurvey", err.Message);
                    }
                }
            }

            return result;
        }

        public static AjaxResults UpdateSurvey(SurveyRequest request)
        {
            var result = new AjaxResults();

            if (!request.Id.HasValue || request.Id.Value == 0)
            {
                result.code = "0";
                result.message = "Survey ID is required for update";
                return result;
            }

            using (var cn = GetOpenConnection())
            {
                using (var transaction = cn.BeginTransaction())
                {
                    try
                    {
                        // Validate input
                        if (string.IsNullOrWhiteSpace(request.Title))
                        {
                            result.code = "0";
                            result.message = "Survey title is required";
                            return result;
                        }

                        if (string.IsNullOrWhiteSpace(request.ValidFrom) || string.IsNullOrWhiteSpace(request.ValidTo))
                        {
                            result.code = "0";
                            result.message = "Valid from and valid to dates are required";
                            return result;
                        }

                        if (request.Questions == null || request.Questions.Count == 0)
                        {
                            result.code = "0";
                            result.message = "At least one question is required";
                            return result;
                        }

                        // Check if survey exists
                        var surveyExists = cn.ExecuteScalar<int>(
                            "SELECT COUNT(*) FROM tbl_survey WHERE id = @id AND deleted_at IS NULL",
                            new { id = request.Id.Value },
                            transaction
                        );

                        if (surveyExists == 0)
                        {
                            transaction.Rollback();
                            result.code = "0";
                            result.message = "Survey not found";
                            return result;
                        }

                        // Update survey
                        cn.Execute(
                            @"UPDATE tbl_survey 
                              SET title = @title, 
                                  description = @description, 
                                  valid_from = @validFrom, 
                                  valid_to = @validTo,
                                  updated_at = GETDATE()
                              WHERE id = @id",
                            new
                            {
                                id = request.Id.Value,
                                title = request.Title,
                                description = request.Description,
                                validFrom = request.ValidFrom,
                                validTo = request.ValidTo
                            },
                            transaction
                        );

                        // Check if survey has responses before deleting questions
                        var hasResponses = cn.ExecuteScalar<int>(
                            "SELECT COUNT(*) FROM tbl_survey_response resp JOIN tbl_survey_question q ON resp.question_id = q.id WHERE q.survey_id = @id",
                            new { id = request.Id.Value },
                            transaction
                        );

                        if (hasResponses > 0)
                        {
                            // If there are responses, we should probably soft-delete questions instead of hard-deleting
                            // or just update the survey metadata and add new questions, while keeping old ones for history.
                            // For simplicity in this refactor, let's just update the survey title/desc and add new questions
                            // without deleting the old ones, or throw an error/message.
                            
                            // A better strategy is to soft-delete questions that are not in the new request.
                            cn.Execute(
                                "UPDATE tbl_survey_question SET deleted_at = GETDATE() WHERE survey_id = @surveyId AND deleted_at IS NULL",
                                new { surveyId = request.Id.Value },
                                transaction
                            );
                        }
                        else
                        {
                            // No responses, safe to hard delete
                            cn.Execute(
                                @"DELETE FROM tbl_survey_option 
                                  WHERE question_id IN (SELECT id FROM tbl_survey_question WHERE survey_id = @surveyId)",
                                new { surveyId = request.Id.Value },
                                transaction
                            );

                            cn.Execute(
                                "DELETE FROM tbl_survey_question WHERE survey_id = @surveyId",
                                new { surveyId = request.Id.Value },
                                transaction
                            );
                        }

                        // Insert new questions
                        foreach (var question in request.Questions)
                        {
                            if (string.IsNullOrWhiteSpace(question.Text))
                            {
                                transaction.Rollback();
                                result.code = "0";
                                result.message = "All questions must have text";
                                return result;
                            }

                            var questionId = cn.ExecuteScalar<int>(
                                @"INSERT INTO tbl_survey_question (survey_id, question_text, question_type, is_required, created_at)
                                  VALUES (@surveyId, @text, @type, @required, GETDATE());
                                  SELECT CAST(SCOPE_IDENTITY() as int);",
                                new
                                {
                                    surveyId = request.Id.Value,
                                    text = question.Text,
                                    type = question.Type,
                                    required = question.Required
                                },
                                transaction
                            );

                            // Insert options for selection type questions
                            if (question.Type == "selection" && question.Options != null && question.Options.Count > 0)
                            {
                                var validOptions = question.Options.Where(o => !string.IsNullOrWhiteSpace(o)).ToList();

                                if (validOptions.Count < 2)
                                {
                                    transaction.Rollback();
                                    result.code = "0";
                                    result.message = "Multiple choice questions must have at least 2 options";
                                    return result;
                                }

                                foreach (var option in validOptions)
                                {
                                    cn.Execute(
                                        @"INSERT INTO tbl_survey_option (question_id, option_text, created_at)
                                          VALUES (@questionId, @optionText, GETDATE())",
                                        new
                                        {
                                            questionId = questionId,
                                            optionText = option
                                        },
                                        transaction
                                    );
                                }
                            }
                        }

                        transaction.Commit();

                        result.code = "1";
                        result.title = "Success";
                        result.message = "Survey updated successfully";

                        LogAudit(0, "Survey Updated", $"Survey '{request.Title}' (ID: {request.Id.Value}) updated successfully");
                    }
                    catch (Exception err)
                    {
                        transaction.Rollback();
                        result.code = "0";
                        result.title = "Error";
                        result.message = "Failed to update survey. Please try again.";
                        LogError("UpdateSurvey", err.Message);
                    }
                }
            }

            return result;
        }

        public static AjaxResults GetSurveyById(int id)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection(true))
            {
                try
                {
                    var sql = @"
                        SELECT id, title, description, valid_from, valid_to, status, created_at
                        FROM tbl_survey 
                        WHERE id = @id AND deleted_at IS NULL;

                        SELECT id, survey_id, question_text, question_type, is_required, created_at
                        FROM tbl_survey_question
                        WHERE survey_id = @id AND deleted_at IS NULL
                        ORDER BY id;

                        SELECT o.id, o.question_id, o.option_text
                        FROM tbl_survey_option o
                        JOIN tbl_survey_question q ON o.question_id = q.id
                        WHERE q.survey_id = @id AND q.deleted_at IS NULL
                        ORDER BY o.id;";

                    using (var multi = cn.QueryMultiple(sql, new { id = id }))
                    {
                        var survey = multi.Read<SurveyDTO>().FirstOrDefault();
                        if (survey == null)
                        {
                            result.code = "0";
                            result.message = "Survey not found";
                            return result;
                        }

                        var questions = multi.Read<QuestionDTO>().ToList();
                        var options = multi.Read<dynamic>().ToList();

                        foreach (var question in questions)
                        {
                            if (question.question_type == "selection")
                            {
                                question.options = options
                                    .Where(o => (int)o.question_id == question.id)
                                    .Select(o => (string)o.option_text)
                                    .ToList();
                            }
                            else
                            {
                                question.options = new List<string>();
                            }
                        }

                        survey.questions = questions;
                        result.survey = survey;
                        result.code = "1";
                        result.message = "Survey loaded successfully";
                    }
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.message = "Failed to load survey";
                    LogError("GetSurveyById", err.Message);
                }
            }

            return result;
        }

        public static AjaxResults GetAllSurveys(int? userId = null)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    // Get all surveys with statistics
                    var surveys = cn.Query<SurveyListDTO>(
                        @"SELECT 
                    s.id,
                    s.title,
                    s.description,
                    s.valid_from,
                    s.valid_to,
                    s.status,
                    s.created_at,
                    COUNT(DISTINCT q.id) as questionCount,
                    COUNT(DISTINCT sr.id) as recipientCount,
                    COUNT(DISTINCT CASE WHEN sr.completed = 1 THEN sr.id END) as responseCount
                FROM tbl_survey s
                LEFT JOIN tbl_survey_question q ON s.id = q.survey_id
                LEFT JOIN tbl_survey_recipient sr ON s.id = sr.survey_id
                WHERE s.deleted_at IS NULL
                GROUP BY s.id, s.title, s.description, s.valid_from, s.valid_to, s.status, s.created_at
                ORDER BY s.created_at DESC"
                    ).ToList();

                    result.code = "1";
                    result.message = "Surveys loaded successfully";
                    result.surveys = surveys;
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.message = "Failed to load surveys";
                    result.surveys = new List<SurveyListDTO>();
                    LogError("GetAllSurveys", err.Message);
                }
            }

            return result;
        }

        public static AjaxResults DeleteSurvey(int id)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                using (var transaction = cn.BeginTransaction())
                {
                    try
                    {
                        // Check if survey exists
                        var survey = cn.QueryFirstOrDefault<SurveyDTO>(
                            "SELECT * FROM tbl_survey WHERE id = @id AND deleted_at IS NULL",
                            new { id = id },
                            transaction
                        );

                        if (survey == null)
                        {
                            result.code = "0";
                            result.message = "Survey not found";
                            return result;
                        }

                        // Check if survey has responses
                        var hasResponses = cn.ExecuteScalar<int>(
                            @"SELECT COUNT(*) 
                      FROM tbl_survey_recipient 
                      WHERE survey_id = @surveyId AND completed = 1",
                            new { surveyId = id },
                            transaction
                        );

                        if (hasResponses > 0)
                        {
                            result.code = "0";
                            result.title = "Cannot Delete";
                            result.message = "This survey has responses and cannot be deleted. You can archive it instead.";
                            return result;
                        }

                        // Soft delete survey (set deleted_at timestamp)
                        cn.Execute(
                            "UPDATE tbl_survey SET deleted_at = GETDATE() WHERE id = @id",
                            new { id = id },
                            transaction
                        );

                        transaction.Commit();

                        result.code = "1";
                        result.title = "Success";
                        result.message = "Survey deleted successfully";

                        LogAudit(0, "Survey Deleted", $"Survey ID: {id} ('{survey.title}') deleted successfully");
                    }
                    catch (Exception err)
                    {
                        transaction.Rollback();
                        result.code = "0";
                        result.title = "Error";
                        result.message = "Failed to delete survey. Please try again.";
                        LogError("DeleteSurvey", err.Message);
                    }
                }
            }

            return result;
        }
        // Get survey recipients
        public static AjaxResults GetSurveyRecipients(int surveyId)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    // Get survey info
                    var survey = cn.QueryFirstOrDefault<SurveyDTO>(
                        @"SELECT id, title, description, valid_from, valid_to 
                  FROM tbl_survey 
                  WHERE id = @id AND deleted_at IS NULL",
                        new { id = surveyId }
                    );

                    if (survey == null)
                    {
                        result.code = "0";
                        result.message = "Survey not found";
                        return result;
                    }

                    // Get recipients
                    var recipients = cn.Query<RecipientDTO>(
                        @"SELECT id, survey_id, recipient_email, recipient_name, 
                         sent_at, completed, completed_at, created_at
                  FROM tbl_survey_recipient
                  WHERE survey_id = @surveyId
                  ORDER BY created_at DESC",
                        new { surveyId = surveyId }
                    ).ToList();

                    result.code = "1";
                    result.message = "Recipients loaded successfully";
                    result.survey = survey;
                    result.recipients = recipients;
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.message = "Failed to load recipients";
                    LogError("GetSurveyRecipients", err.Message);
                }
            }

            return result;
        }

        // Add recipients
        public static AjaxResults AddRecipients(int surveyId, List<RecipientItem> recipients)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                using (var transaction = cn.BeginTransaction())
                {
                    try
                    {
                        // Validate survey exists
                        var surveyExists = cn.ExecuteScalar<int>(
                            "SELECT COUNT(*) FROM tbl_survey WHERE id = @id AND deleted_at IS NULL",
                            new { id = surveyId },
                            transaction
                        );

                        if (surveyExists == 0)
                        {
                            result.code = "0";
                            result.message = "Survey not found";
                            return result;
                        }

                        if (recipients == null || recipients.Count == 0)
                        {
                            result.code = "0";
                            result.message = "No recipients provided";
                            return result;
                        }

                        int addedCount = 0;
                        int duplicateCount = 0;

                        foreach (var recipient in recipients)
                        {
                            if (string.IsNullOrWhiteSpace(recipient.Email))
                                continue;

                            // Check if recipient already exists
                            var exists = cn.ExecuteScalar<int>(
                                @"SELECT COUNT(*) FROM tbl_survey_recipient 
                          WHERE survey_id = @surveyId AND recipient_email = @email",
                                new { surveyId = surveyId, email = recipient.Email },
                                transaction
                            );

                            if (exists > 0)
                            {
                                duplicateCount++;
                                continue;
                            }

                            // Insert recipient
                            cn.Execute(
                                @"INSERT INTO tbl_survey_recipient 
                          (survey_id, recipient_email, recipient_name, created_at)
                          VALUES (@surveyId, @email, @name, GETDATE())",
                                new
                                {
                                    surveyId = surveyId,
                                    email = recipient.Email,
                                    name = recipient.Name
                                },
                                transaction
                            );

                            addedCount++;
                        }

                        transaction.Commit();

                        result.code = "1";
                        result.title = "Success";
                        result.message = $"Added {addedCount} recipient(s)" +
                            (duplicateCount > 0 ? $". {duplicateCount} duplicate(s) skipped." : "");

                        LogAudit(0, "Recipients Added", $"Survey ID: {surveyId}, Added: {addedCount}");
                    }
                    catch (Exception err)
                    {
                        transaction.Rollback();
                        result.code = "0";
                        result.title = "Error";
                        result.message = "Failed to add recipients";
                        LogError("AddRecipients", err.Message);
                    }
                }
            }

            return result;
        }

        // Delete recipient
        public static AjaxResults DeleteRecipient(int id)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    // Check if recipient has completed the survey
                    var recipient = cn.QueryFirstOrDefault<RecipientDTO>(
                        "SELECT * FROM tbl_survey_recipient WHERE id = @id",
                        new { id = id }
                    );

                    if (recipient == null)
                    {
                        result.code = "0";
                        result.message = "Recipient not found";
                        return result;
                    }

                    if (recipient.completed)
                    {
                        result.code = "0";
                        result.message = "Cannot delete recipient who has completed the survey";
                        return result;
                    }

                    // Delete recipient
                    cn.Execute(
                        "DELETE FROM tbl_survey_recipient WHERE id = @id",
                        new { id = id }
                    );

                    result.code = "1";
                    result.message = "Recipient deleted successfully";

                    LogAudit(0, "Recipient Deleted", $"Recipient ID: {id}");
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.message = "Failed to delete recipient";
                    LogError("DeleteRecipient", err.Message);
                }
            }

            return result;
        }

        // Get survey analytics
        public static AjaxResults GetSurveyAnalytics(int surveyId)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection(true))
            {
                try
                {
                    var sql = @"
                        -- 1. Survey Info
                        SELECT s.id, s.title, s.description, s.valid_from, s.valid_to,
                               COUNT(DISTINCT sr.id) as totalRecipients,
                               COUNT(DISTINCT CASE WHEN sr.completed = 1 THEN sr.id END) as totalResponses
                        FROM tbl_survey s
                        LEFT JOIN tbl_survey_recipient sr ON s.id = sr.survey_id
                        WHERE s.id = @surveyId AND s.deleted_at IS NULL
                        GROUP BY s.id, s.title, s.description, s.valid_from, s.valid_to;

                        -- 2. Questions
                        SELECT q.id as questionId, q.question_text as questionText, q.question_type as questionType,
                               COUNT(DISTINCT resp.recipient_id) as responseCount
                        FROM tbl_survey_question q
                        LEFT JOIN tbl_survey_response resp ON q.id = resp.question_id
                        WHERE q.survey_id = @surveyId AND q.deleted_at IS NULL
                        GROUP BY q.id, q.question_text, q.question_type
                        ORDER BY q.id;

                        -- 3. Options (for selection/yesno stats)
                        SELECT o.id, o.question_id, o.option_text,
                               (SELECT COUNT(*) FROM tbl_survey_response r WHERE r.option_id = o.id) as answerCount
                        FROM tbl_survey_option o
                        JOIN tbl_survey_question q ON o.question_id = q.id
                        WHERE q.survey_id = @surveyId AND q.deleted_at IS NULL;

                        -- 4. Text/Date Responses (Top 10 per question)
                        SELECT r.question_id, r.answer_text, r.created_at
                        FROM tbl_survey_response r
                        JOIN tbl_survey_question q ON r.question_id = q.id
                        WHERE q.survey_id = @surveyId AND q.question_type NOT IN ('selection', 'yesno')
                        AND r.answer_text IS NOT NULL
                        ORDER BY r.created_at DESC;";

                    using (var multi = cn.QueryMultiple(sql, new { surveyId = surveyId }))
                    {
                        var survey = multi.Read<dynamic>().FirstOrDefault();
                        if (survey == null)
                        {
                            result.code = "0";
                            result.message = "Survey not found";
                            return result;
                        }

                        var questions = multi.Read<dynamic>().ToList();
                        var options = multi.Read<dynamic>().ToList();
                        var textResponses = multi.Read<dynamic>().ToList();

                        var questionAnalytics = new List<dynamic>();

                        foreach (var question in questions)
                        {
                            var answers = new List<dynamic>();

                            if (question.questionType == "selection")
                            {
                                var qOptions = options.Where(o => o.question_id == question.questionId).ToList();
                                foreach (var opt in qOptions)
                                {
                                    answers.Add(new
                                    {
                                        answer = opt.option_text,
                                        count = opt.answerCount,
                                        percentage = question.responseCount > 0 ? Math.Round((decimal)opt.answerCount * 100 / (int)question.responseCount, 2) : 0
                                    });
                                }
                            }
                            else if (question.questionType == "yesno")
                            {
                                // Handle yes/no via virtual options or direct query if needed. 
                                // Since original code queried responses, let's keep it simple or fetch stats.
                                // Quick optimization: fetch stats in a separate small query or group here.
                                // For brevity and consistent optimization:
                                answers = cn.Query(@"
                                    SELECT answer_text as answer, COUNT(*) as count,
                                           CAST(COUNT(*) * 100.0 / NULLIF(@total, 0) AS DECIMAL(5,2)) as percentage
                                    FROM tbl_survey_response
                                    WHERE question_id = @qid
                                    GROUP BY answer_text", 
                                    new { qid = (int)question.questionId, total = (int)question.responseCount }).ToList();
                            }
                            else
                            {
                                answers = textResponses
                                    .Where(r => r.question_id == question.questionId)
                                    .Take(10)
                                    .Select(r => new { answer = (string)r.answer_text, count = 1, percentage = 0 })
                                    .Cast<dynamic>()
                                    .ToList();
                            }

                            questionAnalytics.Add(new
                            {
                                questionId = question.questionId,
                                questionText = question.questionText,
                                questionType = question.questionType,
                                responseCount = question.responseCount,
                                answers = answers
                            });
                        }

                        result.analytics = new
                        {
                            surveyId = survey.id,
                            surveyTitle = survey.title,
                            description = survey.description,
                            validFrom = survey.valid_from,
                            validTo = survey.valid_to,
                            totalRecipients = survey.totalRecipients,
                            totalResponses = survey.totalResponses,
                            completionRate = survey.totalRecipients > 0 ? Math.Round((decimal)survey.totalResponses / survey.totalRecipients * 100, 2) : 0,
                            questions = questionAnalytics
                        };
                        result.code = "1";
                    }
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.message = "Failed to load analytics";
                    LogError("GetSurveyAnalytics", err.Message);
                }
            }

            return result;
        }

        // Helper methods
        private static void LogAudit(int userId, string action, string details)
        {
            try
            {
                using (var cn = GetOpenConnection())
                {
                    cn.Execute(
                        @"INSERT INTO tbl_audit_log (user_id, action, details, created_at)
                          VALUES (@userId, @action, @details, GETDATE())",
                        new { userId, action, details }
                    );
                }
            }
            catch
            {
                // Silent fail for audit logging
            }
        }

        public static void LogError(string source, string message)
        {
            try
            {
                using (var cn = GetOpenConnection())
                {
                    cn.Execute(
                        @"INSERT INTO tbl_error_log (source, message, created_at)
                          VALUES (@source, @message, GETDATE())",
                        new { source, message }
                    );
                }
            }
            catch
            {
                // Silent fail for error logging
            }
        }

        public static AjaxResults SendSurveyLink(int recipientId)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                using (var transaction = cn.BeginTransaction())
                {
                    try
                    {
                        // Get recipient details
                        var recipient = cn.QueryFirstOrDefault<RecipientDTO>(
                            @"SELECT r.*, s.title, s.id as survey_id
                      FROM tbl_survey_recipient r
                      INNER JOIN tbl_survey s ON r.survey_id = s.id
                      WHERE r.id = @recipientId",
                            new { recipientId = recipientId },
                            transaction
                        );

                        if (recipient == null)
                        {
                            result.code = "0";
                            result.message = "Recipient not found";
                            return result;
                        }

                        // Check if already sent
                        if (recipient.sent_at.HasValue)
                        {
                            result.code = "0";
                            result.message = "Survey link has already been sent to this recipient";
                            return result;
                        }

                        // Generate unique token for the recipient
                        string token = Guid.NewGuid().ToString("N");

                        // Update recipient with token and sent_at
                        cn.Execute(
                            @"UPDATE tbl_survey_recipient 
                      SET unique_token = @token, sent_at = GETDATE()
                      WHERE id = @recipientId",
                            new { token = token, recipientId = recipientId },
                            transaction
                        );

                        // Generate survey link
                        string surveyLink = $"http://localhost:55702/Me?token={token}";

                        // Send email
                        string subject = $"Survey Invitation: {recipient.title}";
                        string body = GetSurveyEmailTemplate(
                            recipient.recipient_name ?? "Valued Participant",
                            recipient.title,
                            surveyLink
                        );

                        bool emailSent = SendEmail(recipient.recipient_email, subject, body);

                        if (!emailSent)
                        {
                            transaction.Rollback();
                            result.code = "0";
                            result.message = "Failed to send email";
                            return result;
                        }

                        transaction.Commit();

                        result.code = "1";
                        result.message = "Survey link sent successfully";

                        LogAudit(0, "Survey Link Sent",
                            $"Survey link sent to {recipient.recipient_email} for survey '{recipient.title}'");
                    }
                    catch (Exception err)
                    {
                        transaction.Rollback();
                        result.code = "0";
                        result.message = "Failed to send survey link";
                        LogError("SendSurveyLink", err.Message);
                    }
                }
            }

            return result;
        }

        // Get recipients for analytics (simplified version)
        public static AjaxResults GetSurveyRecipientsForAnalytics(int surveyId)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    // Get recipients with completion status
                    var recipients = cn.Query<RecipientAnalyticsDTO>(
                        @"SELECT 
                    id,
                    recipient_name as name,
                    recipient_email as email,
                    sent_at as sentAt,
                    completed,
                    completed_at as completedAt
                FROM tbl_survey_recipient
                WHERE survey_id = @surveyId
                ORDER BY id",
                        new { surveyId = surveyId }
                    ).ToList();

                    result.code = "1";
                    result.message = "Recipients loaded successfully";
                    result.recipientsAnalytics = recipients;
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.message = "Failed to load recipients";
                    LogError("GetSurveyRecipientsForAnalytics", err.Message);
                }
            }

            return result;
        }

        // Get survey responses with answers
        public static AjaxResults GetSurveyResponses(int surveyId)
        {
            var result = new AjaxResults();
            using (var cn = GetOpenConnection(true))
            {
                try
                {
                    var sql = @"
                        -- 1. All Recipients
                        SELECT id as recipientId, recipient_name as name, recipient_email as email, 
                               sent_at as sentAt, completed, completed_at as submittedAt
                        FROM tbl_survey_recipient 
                        WHERE survey_id = @surveyId 
                        ORDER BY completed DESC, completed_at DESC, id ASC;

                        -- 2. All Responses for this Survey
                        SELECT r.recipient_id, r.question_id, r.answer_text, r.option_id
                        FROM tbl_survey_response r
                        JOIN tbl_survey_question q ON r.question_id = q.id
                        WHERE q.survey_id = @surveyId;

                        -- 3. All Options for this Survey
                        SELECT o.id, o.option_text, o.question_id
                        FROM tbl_survey_option o
                        JOIN tbl_survey_question q ON o.question_id = q.id
                        WHERE q.survey_id = @surveyId;";

                    using (var multi = cn.QueryMultiple(sql, new { surveyId = surveyId }))
                    {
                        var allRecipients = multi.Read<dynamic>().ToList();
                        var allAnswers = multi.Read<dynamic>().ToList();
                        var allOptions = multi.Read<dynamic>().ToList();

                        var responsesList = new List<dynamic>();

                        foreach (var recipient in allRecipients)
                        {
                            var answersDict = new Dictionary<string, string>();
                            var recipientAnswers = allAnswers.Where(a => a.recipient_id == recipient.recipientId).ToList();

                            foreach (var answer in recipientAnswers)
                            {
                                string answerValue = answer.answer_text;

                                if (answer.option_id != null)
                                {
                                    var option = allOptions.FirstOrDefault(o => o.id == (int)answer.option_id);
                                    if (option != null)
                                    {
                                        answerValue = option.option_text;
                                    }
                                }

                                answersDict[answer.question_id.ToString()] = answerValue ?? "";
                            }

                            responsesList.Add(new
                            {
                                id = recipient.recipientId,
                                recipientId = recipient.recipientId,
                                name = recipient.name,
                                email = recipient.email,
                                sentAt = recipient.sentAt,
                                completed = recipient.completed,
                                submittedAt = recipient.submittedAt,
                                surveyId = surveyId,
                                answers = answersDict,
                                status = recipient.completed ? "Completed" :
                                        (recipient.sentAt != null ? "Sent" : "Pending")
                            });
                        }

                        result.code = "1";
                        result.message = "Responses loaded successfully";
                        result.responses = responsesList;
                    }
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.message = "Failed to load responses";
                    result.responses = new List<dynamic>();
                    LogError("GetSurveyResponses", err.Message);
                }
            }

            return result;
        }
        // Resend survey link to recipient
        public static AjaxResults ResendSurveyLink(int recipientId)
        {
            var result = new AjaxResults();

            using (var cn = GetOpenConnection())
            {
                try
                {
                    // Get recipient details
                    var recipient = cn.QueryFirstOrDefault<dynamic>(
                        @"SELECT r.*, s.title
                  FROM tbl_survey_recipient r
                  INNER JOIN tbl_survey s ON r.survey_id = s.id
                  WHERE r.id = @recipientId",
                        new { recipientId = recipientId }
                    );

                    if (recipient == null)
                    {
                        result.code = "0";
                        result.message = "Recipient not found";
                        return result;
                    }

                    // Check if already completed
                    if (recipient.completed)
                    {
                        result.code = "0";
                        result.message = "This recipient has already completed the survey";
                        return result;
                    }

                    // Check if sent before
                    if (recipient.sent_at == null || string.IsNullOrEmpty(recipient.unique_token))
                    {
                        result.code = "0";
                        result.message = "Survey link has not been sent yet. Use 'Send' instead.";
                        return result;
                    }

                    // Generate survey link with existing token
                    //string surveyLink = $"https://yourwebsite.com/Survey/Take?token={recipient.unique_token}";
                    string surveyLink = $"http://localhost:55702/Me?token={recipient.unique_token}";

                    // Send email
                    string subject = $"Reminder: Survey Invitation - {recipient.title}";
                    string body = GetSurveyReminderEmailTemplate(
                        recipient.recipient_name ?? "Valued Participant",
                        recipient.title,
                        surveyLink
                    );

                    bool emailSent = SendEmail(recipient.recipient_email, subject, body);

                    if (!emailSent)
                    {
                        result.code = "0";
                        result.message = "Failed to send email";
                        return result;
                    }

                    result.code = "1";
                    result.message = "Survey link resent successfully";

                    LogAudit(0, "Survey Link Resent",
                        $"Survey link resent to {recipient.recipient_email} for survey '{recipient.title}'");
                }
                catch (Exception err)
                {
                    result.code = "0";
                    result.message = "Failed to resend survey link";
                    LogError("ResendSurveyLink", err.Message);
                }
            }

            return result;
        }

        // Send survey links to all pending recipients
        public static AjaxResults SendToAllPending(int surveyId)
        {
            var result = new AjaxResults();
            int sentCount = 0;

            using (var cn = GetOpenConnection())
            {
                using (var transaction = cn.BeginTransaction())
                {
                    try
                    {
                        // Get survey details
                        var survey = cn.QueryFirstOrDefault<SurveyDTO>(
                            "SELECT * FROM tbl_survey WHERE id = @id AND deleted_at IS NULL",
                            new { id = surveyId },
                            transaction
                        );

                        if (survey == null)
                        {
                            result.code = "0";
                            result.message = "Survey not found";
                            return result;
                        }

                        // Get all pending recipients (not sent and not completed)
                        var recipients = cn.Query<RecipientDTO>(
                            @"SELECT * FROM tbl_survey_recipient
                      WHERE survey_id = @surveyId 
                      AND sent_at IS NULL 
                      AND completed = 0",
                            new { surveyId = surveyId },
                            transaction
                        ).ToList();

                        if (recipients.Count == 0)
                        {
                            result.code = "0";
                            result.message = "No pending recipients found";
                            return result;
                        }

                        List<string> failedEmails = new List<string>();

                        foreach (var recipient in recipients)
                        {
                            try
                            {
                                // Generate unique token for the recipient
                                string token = Guid.NewGuid().ToString("N");

                                // Update recipient with token and sent_at
                                cn.Execute(
                                    @"UPDATE tbl_survey_recipient 
                              SET unique_token = @token, sent_at = GETDATE()
                              WHERE id = @recipientId",
                                    new { token = token, recipientId = recipient.id },
                                    transaction
                                );

                                // Generate survey link

                                string surveyLink = $"http://localhost:55702/Me?token={token}";
                                //string surveyLink = $"https://yourwebsite.com/Survey/Take?token={token}";

                                // Send email
                                string subject = $"Survey Invitation: {survey.title}";
                                string body = GetSurveyEmailTemplate(
                                    recipient.recipient_name ?? "Valued Participant",
                                    survey.title,
                                    surveyLink
                                );

                                bool emailSent = SendEmail(recipient.recipient_email, subject, body);

                                if (emailSent)
                                {
                                    sentCount++;
                                }
                                else
                                {
                                    failedEmails.Add(recipient.recipient_email);
                                }
                            }
                            catch (Exception err)
                            {
                                failedEmails.Add(recipient.recipient_email);
                                LogError("SendToAllPending_Individual",
                                    $"Failed to send to {recipient.recipient_email}: {err.Message}");
                            }
                        }

                        transaction.Commit();

                        result.code = "1";
                        result.sentCount = sentCount;
                        result.message = $"Successfully sent survey links to {sentCount} recipient(s)" +
                            (failedEmails.Count > 0 ? $". Failed to send to {failedEmails.Count} recipient(s)." : "");

                        LogAudit(0, "Bulk Survey Links Sent",
                            $"Survey '{survey.title}' (ID: {surveyId}): Sent to {sentCount} recipients");
                    }
                    catch (Exception err)
                    {
                        transaction.Rollback();
                        result.code = "0";
                        result.message = "Failed to send survey links";
                        result.sentCount = 0;
                        LogError("SendToAllPending", err.Message);
                    }
                }
            }

            return result;
        }

        // Email sending helper method
        private static bool SendEmail(string toEmail, string subject, string body)
        {
            try
            {
                using (MailMessage mail = new MailMessage())
                {
                    mail.From = new MailAddress("support@surveyhub.co.za"); // Fixed typo
                    mail.To.Add(toEmail);
                    mail.Subject = subject;
                    mail.Body = body;
                    mail.IsBodyHtml = true;

                    string smtpHost = ConfigurationManager.AppSettings["SmtpHost"] ?? "mail.surveyhub.co.za";
                    int smtpPort = int.Parse(ConfigurationManager.AppSettings["SmtpPort"] ?? "587");
                    string smtpUser = ConfigurationManager.AppSettings["SmtpUser"] ?? "support@surveyhub.co.za";
                    string smtpPass = ConfigurationManager.AppSettings["SmtpPass"] ?? "Enkw@610230";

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

        // Email template for survey invitation
        private static string GetSurveyEmailTemplate(string recipientName, string surveyTitle, string surveyLink)
        {
            try
            {
                string templatePath = System.Web.HttpContext.Current.Server.MapPath("/Templates/SurveyInvitation.html");

                if (File.Exists(templatePath))
                {
                    string content = File.ReadAllText(templatePath);
                    content = content.Replace("##name##", recipientName);
                    content = content.Replace("##surveyTitle##", surveyTitle);
                    content = content.Replace("##surveyLink##", surveyLink);
                    return content;
                }
            }
            catch (Exception err)
            {
                LogError("GetSurveyEmailTemplate", err.Message);
            }

            // Fallback template
            return $@"
        <!DOCTYPE html>
        <html>
        <head>
            <style>
                body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #333; }}
                .container {{ max-width: 600px; margin: 0 auto; padding: 20px; }}
                .header {{ background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); 
                           color: white; padding: 30px; text-align: center; border-radius: 10px 10px 0 0; }}
                .content {{ background: #f9f9f9; padding: 30px; border-radius: 0 0 10px 10px; }}
                .button {{ display: inline-block; padding: 15px 30px; background: #667eea; 
                          color: white; text-decoration: none; border-radius: 5px; 
                          font-weight: bold; margin: 20px 0; }}
                .footer {{ text-align: center; margin-top: 30px; color: #666; font-size: 12px; }}
            </style>
        </head>
        <body>
            <div class='container'>
                <div class='header'>
                    <h1>Survey Invitation</h1>
                </div>
                <div class='content'>
                    <h2>Hello {recipientName},</h2>
                    <p>You have been invited to participate in our survey:</p>
                    <h3 style='color: #667eea;'>{surveyTitle}</h3>
                    <p>Your feedback is valuable to us and will help us improve our services. 
                       The survey should take only a few minutes to complete.</p>
                    <div style='text-align: center;'>
                        <a href='{surveyLink}' class='button'>Take Survey Now</a>
                    </div>
                    <p>Or copy and paste this link into your browser:</p>
                    <p style='background: #fff; padding: 10px; border: 1px solid #ddd; 
                              border-radius: 5px; word-break: break-all;'>{surveyLink}</p>
                    <p>Thank you for your time and participation!</p>
                </div>
                <div class='footer'>
                    <p>Best regards,<br>TeloLeads Team</p>
                    <p>© 2025 TeloLeads. All rights reserved.</p>
                </div>
            </div>
        </body>
        </html>";
        }

        // Email template for survey reminder
        private static string GetSurveyReminderEmailTemplate(string recipientName, string surveyTitle, string surveyLink)
        {
            try
            {
                string templatePath = System.Web.HttpContext.Current.Server.MapPath("/Templates/SurveyReminder.html");

                if (File.Exists(templatePath))
                {
                    string content = File.ReadAllText(templatePath);
                    content = content.Replace("##name##", recipientName);
                    content = content.Replace("##surveyTitle##", surveyTitle);
                    content = content.Replace("##surveyLink##", surveyLink);
                    return content;
                }
            }
            catch (Exception err)
            {
                LogError("GetSurveyReminderEmailTemplate", err.Message);
            }

            // Fallback template
            return $@"
        <!DOCTYPE html>
        <html>
        <head>
            <style>
                body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #333; }}
                .container {{ max-width: 600px; margin: 0 auto; padding: 20px; }}
                .header {{ background: linear-gradient(135deg, #f093fb 0%, #f5576c 100%); 
                           color: white; padding: 30px; text-align: center; border-radius: 10px 10px 0 0; }}
                .content {{ background: #f9f9f9; padding: 30px; border-radius: 0 0 10px 10px; }}
                .button {{ display: inline-block; padding: 15px 30px; background: #f5576c; 
                          color: white; text-decoration: none; border-radius: 5px; 
                          font-weight: bold; margin: 20px 0; }}
                .reminder-box {{ background: #fff3cd; border-left: 4px solid #ffc107; 
                                padding: 15px; margin: 20px 0; }}
                .footer {{ text-align: center; margin-top: 30px; color: #666; font-size: 12px; }}
            </style>
        </head>
        <body>
            <div class='container'>
                <div class='header'>
                    <h1>📋 Survey Reminder</h1>
                </div>
                <div class='content'>
                    <h2>Hello {recipientName},</h2>
                    <div class='reminder-box'>
                        <strong>⏰ Reminder:</strong> We noticed you haven't completed the survey yet.
                    </div>
                    <p>This is a friendly reminder about our survey:</p>
                    <h3 style='color: #f5576c;'>{surveyTitle}</h3>
                    <p>Your input is important to us! If you have a few minutes, 
                       we would greatly appreciate your participation.</p>
                    <div style='text-align: center;'>
                        <a href='{surveyLink}' class='button'>Complete Survey</a>
                    </div>
                    <p>Or copy and paste this link into your browser:</p>
                    <p style='background: #fff; padding: 10px; border: 1px solid #ddd; 
                              border-radius: 5px; word-break: break-all;'>{surveyLink}</p>
                    <p>Thank you for your time!</p>
                </div>
                <div class='footer'>
                    <p>Best regards,<br>TeloLeads Team</p>
                    <p>© 2025 TeloLeads. All rights reserved.</p>
                </div>
            </div>
        </body>
        </html>";
        }
    }


    // Request models (moved from controller for consistency)
    public class SurveyRequest
    {
        public int? Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string ValidFrom { get; set; }
        public string ValidTo { get; set; }
        public List<QuestionRequest> Questions { get; set; }
    }

    public class QuestionRequest
    {
        public long Id { get; set; }
        public string Text { get; set; }
        public string Type { get; set; }
        public bool Required { get; set; }
        public List<string> Options { get; set; }
    }
}