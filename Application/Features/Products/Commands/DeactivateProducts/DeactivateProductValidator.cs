using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Products.Commands.DeactivateProducts
{
    public class DeactivateProductValidator : AbstractValidator<DeactivateProductCommand>
    {
        public DeactivateProductValidator()
        {
            RuleFor(x => x.ProductId).GreaterThan(0).WithMessage("رقم المنتج غير صالح.");
        }
    }
}
