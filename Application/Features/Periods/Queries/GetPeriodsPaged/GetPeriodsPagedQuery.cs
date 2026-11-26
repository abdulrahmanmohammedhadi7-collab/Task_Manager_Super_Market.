using Application.Common.Models;
using Application.DTOs.Periods;
using Application.Interfaces.Models;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Periods.Queries.GetPeriodsPaged
{
    public sealed record GetPeriodsPagedQuery(
    string? SearchTerm = null,
    int? RegisterId = null,
    int? LocationId = null,
    int? OpenedByUserId = null,
    bool? IsClosed = null,
    bool? HasDifference = null,
    DateTime? FromDate = null,
    DateTime? ToDate = null,
    bool? IsActive = true,
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<Result<PagedResult<PeriodListItemDto>>>;
}
