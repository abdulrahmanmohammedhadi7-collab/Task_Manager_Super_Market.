using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{

    public class ReactivateProductResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public bool HasWarning { get; set; } // 🌟 هل يوجد تنبيه؟
    }
}
