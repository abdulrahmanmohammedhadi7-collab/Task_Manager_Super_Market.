using Application.Common.Models;
using Application.DTOs.Periods;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Periods.Queries.GetCurrentOpenPeriod
{
    public sealed record GetCurrentOpenPeriodQuery() : IRequest<Result<CurrentOpenPeriodDto?>>;
}
