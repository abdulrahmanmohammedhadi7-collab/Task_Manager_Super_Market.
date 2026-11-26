using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Constants
{
    public static class InventoryReasonConsts
    {
        public const int Sale = 1;           // SALE
        public const int ReturnIn = 2;       // RETURN_IN
        public const int TransferOut = 3;    // TRANSFER_OUT
        public const int Purchase = 4;       // PURCHASE
        public const int ReturnOut = 5;      // RETURN_OUT
        public const int TransferIn = 6;     // TRANSFER_IN
    }
}
