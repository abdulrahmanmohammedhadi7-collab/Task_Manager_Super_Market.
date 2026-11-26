using Application.DTOs.TransferOrders;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.EntityFrameworkCore;


namespace Inferastructure.Repositories
{
    public class TransferOrderRepository : GenericRepository<TransferOrder>, ITransferOrderRepository
    {
        public TransferOrderRepository(AppDbContext dbContext) : base(dbContext)
        {
        }

        public async Task<PagedResult<TransferOrderListItemDto>> GetTransferOrdersPagedAsync(
            string? searchTerm,
            int? fromLocationId,
            int? toLocationId,
            int? createdByUserId,
            DateTime? fromDate,
            DateTime? toDate,
            bool? isActive,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;

            var query = _dbContext.TransferOrders
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                query = query.Where(t =>
                    t.TransferNumber.StartsWith(term) ||
                    t.FromLocation.LocationName.Contains(term) ||
                    t.ToLocation.LocationName.Contains(term) ||
                    (t.Notes != null && t.Notes.Contains(term)));
            }

            if (fromLocationId.HasValue && fromLocationId.Value > 0)
                query = query.Where(t => t.FromLocationId == fromLocationId.Value);

            if (toLocationId.HasValue && toLocationId.Value > 0)
                query = query.Where(t => t.ToLocationId == toLocationId.Value);

            if (createdByUserId.HasValue && createdByUserId.Value > 0)
                query = query.Where(t => t.CreatedBy == createdByUserId.Value);

            if (fromDate.HasValue)
            {
                DateTime startOfDay = fromDate.Value.Date;
                query = query.Where(t => t.TransferDate >= startOfDay);
            }

            if (toDate.HasValue)
            {
                DateTime startOfNextDay = toDate.Value.Date.AddDays(1);
                query = query.Where(t => t.TransferDate < startOfNextDay);
            }

            if (isActive.HasValue)
                query = query.Where(t => t.IsActive == isActive.Value);

            int totalCount = await query.CountAsync(cancellationToken);

            if (totalCount == 0)
            {
                return new PagedResult<TransferOrderListItemDto>
                {
                    Items = Array.Empty<TransferOrderListItemDto>(),
                    TotalCount = 0,
                    PageNumber = 1,
                    PageSize = pageSize
                };
            }

            int maxPageNumber = (int)Math.Ceiling((double)totalCount / pageSize);
            if (pageNumber > maxPageNumber) pageNumber = maxPageNumber;

            var items = await query
                .OrderByDescending(t => t.TransferDate)
                .ThenByDescending(t => t.TransferId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(t => new TransferOrderListItemDto(
                    t.TransferId,
                    t.TransferNumber,
                    t.TransferDate,
                    t.FromLocationId,
                    t.FromLocation.LocationName,
                    t.ToLocationId,
                    t.ToLocation.LocationName,
                    t.CreatedByNavigation.Username,
                    t.TransferDetails.Count(d => d.IsActive == (t.IsActive == true)),
                    t.TransferDetails
                        .Where(d => d.IsActive == (t.IsActive == true))
                        .Sum(d => (decimal?)(d.Quantity * d.UnitCostSnapshot)) ?? 0m,
                    t.IsActive == true
                ))
                .ToListAsync(cancellationToken);

            return new PagedResult<TransferOrderListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }

        public async Task<TransferOrderFullDetailsDto?> GetTransferOrderFullDetailsAsync(
            int? transferId,
            string? transferNumber,
            CancellationToken cancellationToken = default)
        {
            bool searchById = transferId.HasValue && transferId.Value > 0;
            string? cleanTransferNo = !string.IsNullOrWhiteSpace(transferNumber) ? transferNumber.Trim() : null;

            if (!searchById && cleanTransferNo == null)
                return null;

            // 1. الاستعلام الأول: رأس إذن التحويل (بشرط مفصول لضمان Index Seek)
            var headerQuery = _dbContext.TransferOrders.AsNoTracking();
            headerQuery = searchById
                ? headerQuery.Where(t => t.TransferId == transferId!.Value)
                : headerQuery.Where(t => t.TransferNumber == cleanTransferNo!);

            var header = await headerQuery
                .Select(t => new
                {
                    t.TransferId,
                    t.TransferNumber,
                    t.TransferDate,
                    t.FromLocationId,
                    FromLocationName = t.FromLocation.LocationName,
                    t.ToLocationId,
                    ToLocationName = t.ToLocation.LocationName,
                    CreatedByUserId = t.CreatedBy,
                    CreatedByUsername = t.CreatedByNavigation.Username,
                    t.Notes,
                    IsActive = t.IsActive == true,
                    t.DeactivatedByUserId,
                    DeactivatedByUsername = t.DeactivatedByUser != null ? t.DeactivatedByUser.Username : null,
                    t.DeactivatedDate
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (header == null)
                return null;

            // 2. الاستعلام الثاني: جلب تفاصيل الأصناف المنقولة مسطحة ومرتبة
            var rawItems = await _dbContext.TransferDetails
                .AsNoTracking()
                .Where(d => d.TransferId == header.TransferId && d.IsActive == header.IsActive)
                .OrderBy(d => d.TransferDetailId)
                .Select(d => new
                {
                    d.TransferDetailId,
                    d.UnitId,
                    UnitName = d.Unit.UnitName,
                    Barcode = d.Unit.Barcode,
                    ProductId = d.Unit.ProductId,
                    ProductName = d.Unit.Product.Name,
                    d.Quantity,
                    d.PiecesPerUnitSnapshot,
                    d.UnitCostSnapshot
                })
                .ToListAsync(cancellationToken);

            var itemsDto = rawItems.Select(i => new TransferDetailItemDto(
                TransferDetailId: i.TransferDetailId,
                UnitId: i.UnitId,
                UnitName: i.UnitName,
                Barcode: i.Barcode,
                ProductId: i.ProductId,
                ProductName: i.ProductName,
                Quantity: i.Quantity,
                PiecesPerUnitSnapshot: i.PiecesPerUnitSnapshot,
                TotalBasePieces: Math.Round(i.Quantity * i.PiecesPerUnitSnapshot, 3),
                UnitCostSnapshot: i.UnitCostSnapshot,
                LineTotalCostYER: MoneyCalculator.RoundDecimal(i.Quantity * i.UnitCostSnapshot)
            )).ToList();

            decimal totalCostYER = MoneyCalculator.RoundDecimal(itemsDto.Sum(i => i.LineTotalCostYER));

            return new TransferOrderFullDetailsDto(
                TransferId: header.TransferId,
                TransferNumber: header.TransferNumber,
                TransferDate: header.TransferDate,
                FromLocationId: header.FromLocationId,
                FromLocationName: header.FromLocationName,
                ToLocationId: header.ToLocationId,
                ToLocationName: header.ToLocationName,
                CreatedByUserId: header.CreatedByUserId,
                CreatedByUsername: header.CreatedByUsername,
                Notes: header.Notes,
                IsActive: header.IsActive,
                DeactivatedByUserId: header.DeactivatedByUserId,
                DeactivatedByUsername: header.DeactivatedByUsername,
                DeactivatedDate: header.DeactivatedDate,
                TotalEstimatedCostYER: totalCostYER,
                Items: itemsDto
            );
        }
    }
}
