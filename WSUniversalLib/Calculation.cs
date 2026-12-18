using System;
using System.Collections.Generic;

namespace WSUniversalLib
{
    public class Calculation
    {
        private static readonly Dictionary<int, decimal> CategoryCoeffs =
            new Dictionary<int, decimal> {
                {1, 2.3m },
                {2, 4.5m },
                {3, 2.05m }
        };
        private static readonly Dictionary<int, decimal> PostavshikCoeffs =
            new Dictionary<int, decimal> {
                {1, 0.1m },
                {2, 0.5m },
                {3, 0.3m }
        };

        public int GetQuantityForOrder(int categoryId, int supplierId, int count, float price, float discount)
        {
            decimal categoryCoeff, supplierLoose;

            if (!CategoryCoeffs.TryGetValue(categoryId, out categoryCoeff)) return -1;
            if (!PostavshikCoeffs.TryGetValue(supplierId, out supplierLoose)) return -2;
            if (count <= 0) return -3;
            if (float.IsNaN(price) || float.IsInfinity(price) || price <= 0) return -4;
            if (float.IsNaN(discount) || float.IsInfinity(discount) || discount < 0 || discount > 100) return -5;

            decimal priceWithoutDiscount = (decimal)price * (1m - (decimal)discount / 100m);
            decimal baseQuantity = count * priceWithoutDiscount * categoryCoeff;
            decimal quantityWithLoss = baseQuantity / (1m - supplierLoose);

            return (int)Math.Ceiling(quantityWithLoss);
        }
    }
}
