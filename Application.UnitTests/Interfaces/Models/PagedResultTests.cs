

using Application.Interfaces.Models;
using FluentAssertions;

namespace Application.UnitTests.Interfaces.Models
{
    public class PagedResultTests
    {
        [Theory]
        [InlineData(100, 0, 0)]    // حماية من القسمة على صفر
        [InlineData(100, -10, 0)]  // حجم صفحة سالب
        [InlineData(0, 10, 0)]     // لا توجد بيانات
        [InlineData(3, 10, 1)]     // أقل من صفحة واحدة
        [InlineData(20, 10, 2)]    // مضاعف دقيق
        [InlineData(21, 10, 3)]    // باقي عنصر واحد يفتح صفحة جديدة
        public void TotalPages_ShouldCalculateExpectedPageCount(int totalCount, int pageSize, int expectedTotalPages)
        {
            // Arrange
            var pagedResult = new PagedResult<string>
            {
                TotalCount = totalCount,
                PageSize = pageSize
            };

            // Act
            var totalPages = pagedResult.TotalPages;

            // Assert
            totalPages.Should().Be(expectedTotalPages);
        }
    }
}
