using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Exceptions;

public class ForeignKeyViolationException : Exception
{
    public ForeignKeyViolationException(string message)
        : base(message)
    {
    }
}