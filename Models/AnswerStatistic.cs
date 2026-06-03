using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class AnswerStatistic
    {
        public string Answer { get; set; }
        public int Count { get; set; }
        public decimal Percentage { get; set; }
    }
}