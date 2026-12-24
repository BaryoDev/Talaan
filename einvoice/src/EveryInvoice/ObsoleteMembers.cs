/*
 * Licensed to the Apache Software Foundation (ASF) under one
 * or more contributor license agreements.  See the NOTICE file
 * distributed with this work for additional information
 * regarding copyright ownership.  The ASF licenses this file
 * to you under the Apache License, Version 2.0 (the
 * "License"); you may not use this file except in compliance
 * with the License.  You may obtain a copy of the License at
 *
 *   http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing,
 * software distributed under the License is distributed on an
 * "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
 * KIND, either express or implied.  See the License for the
 * specific language governing permissions and limitations
 * under the License.
 */
// Changed for EveryInvoice: members that ZUGFeRD-csharp had in 16.x and 17.x and removed before 18.0.1. They are here so that a
// project on an older version compiles. None of them can change the meaning of code that compiles with 18.0.1.
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace s2industries.ZUGFeRD
{
    public partial class InvoiceDescriptor
    {
        /// <summary>Adds an allowance or a charge on document level. As in 17.x, the reason code is only used for an allowance.</summary>
        [Obsolete("Please use AddTradeAllowance() or AddTradeCharge() instead.")]
        public void AddTradeAllowanceCharge(bool isDiscount, decimal? basisAmount, CurrencyCodes currency, decimal actualAmount,
                                            string reason, TaxTypes taxTypeCode, TaxCategoryCodes taxCategoryCode, decimal taxPercent,
                                            AllowanceReasonCodes? reasonCode = null)
        {
            if (isDiscount)
            {
                AddTradeAllowance(basisAmount, currency, actualAmount, reason, taxTypeCode, taxCategoryCode, taxPercent, reasonCode);
            }
            else
            {
                AddTradeCharge(basisAmount, currency, actualAmount, reason, taxTypeCode, taxCategoryCode, taxPercent);
            }
        } // !AddTradeAllowanceCharge()


        /// <summary>Adds an allowance or a charge on document level. As in 17.x, the reason code is only used for an allowance.</summary>
        [Obsolete("Please use AddTradeAllowance() or AddTradeCharge() instead.")]
        public void AddTradeAllowanceCharge(bool isDiscount, decimal? basisAmount, CurrencyCodes currency, decimal actualAmount, decimal? chargePercentage,
                                            string reason, TaxTypes taxTypeCode, TaxCategoryCodes taxCategoryCode, decimal taxPercent,
                                            AllowanceReasonCodes? reasonCode = null)
        {
            if (isDiscount)
            {
                AddTradeAllowance(basisAmount, currency, actualAmount, chargePercentage, reason, taxTypeCode, taxCategoryCode, taxPercent, reasonCode);
            }
            else
            {
                AddTradeCharge(basisAmount, currency, actualAmount, chargePercentage, reason, taxTypeCode, taxCategoryCode, taxPercent);
            }
        } // !AddTradeAllowanceCharge()


        /// <summary>All allowances and charges on document level</summary>
        [Obsolete("Please use GetTradeAllowances() or GetTradeCharges() instead.")]
        public IList<AbstractTradeAllowanceCharge> GetTradeAllowanceCharges()
        {
            return this.TradeAllowanceCharges;
        } // !GetTradeAllowanceCharges()


        /// <summary>Adds a line. This is the order of the parameters of 17.3 to 17.5.</summary>
        /// <exception cref="ArgumentNullException">There is no net unit price. It is mandatory in an invoice (BT-146).</exception>
        [Obsolete("Please use AddTradeLineItem(name, netUnitPrice, unitCode, ...) instead.")]
        public TradeLineItem AddTradeLineItem(string name,
                                    QuantityCodes unitCode,
                                    string description = null,
                                    decimal? unitQuantity = null,
                                    decimal? grossUnitPrice = null,
                                    decimal? netUnitPrice = null,
                                    decimal billedQuantity = 0,
                                    decimal? lineTotalAmount = null,
                                    TaxTypes? taxType = null,
                                    TaxCategoryCodes? categoryCode = null,
                                    decimal taxPercent = 0,
                                    string comment = null,
                                    GlobalID id = null,
                                    string sellerAssignedID = "", string buyerAssignedID = "",
                                    string deliveryNoteID = "", DateTime? deliveryNoteDate = null,
                                    string buyerOrderLineID = "", string buyerOrderID = "", DateTime? buyerOrderDate = null,
                                    DateTime? billingPeriodStart = null, DateTime? billingPeriodEnd = null)
        {
            return AddTradeLineItem(name, netUnitPrice ?? throw new ArgumentNullException(nameof(netUnitPrice)), unitCode, description, unitQuantity, grossUnitPrice,
                                    billedQuantity, lineTotalAmount, taxType, categoryCode, taxPercent, comment, id, sellerAssignedID, buyerAssignedID,
                                    deliveryNoteID, deliveryNoteDate, buyerOrderLineID, buyerOrderID, buyerOrderDate, billingPeriodStart, billingPeriodEnd);
        } // !AddTradeLineItem()


        /// <summary>Adds a line. This is the order of the parameters of 17.3 to 17.5.</summary>
        /// <exception cref="ArgumentNullException">There is no net unit price. It is mandatory in an invoice (BT-146).</exception>
        [Obsolete("Please use AddTradeLineItem(lineID, name, netUnitPrice, unitCode, ...) instead.")]
        public TradeLineItem AddTradeLineItem(string lineID,
                                    string name,
                                    QuantityCodes unitCode,
                                    string description = null,
                                    decimal? unitQuantity = null,
                                    decimal? grossUnitPrice = null,
                                    decimal? netUnitPrice = null,
                                    decimal billedQuantity = 0,
                                    decimal? lineTotalAmount = null,
                                    TaxTypes? taxType = null,
                                    TaxCategoryCodes? categoryCode = null,
                                    decimal taxPercent = 0,
                                    string comment = null,
                                    GlobalID id = null,
                                    string sellerAssignedID = "", string buyerAssignedID = "",
                                    string deliveryNoteID = "", DateTime? deliveryNoteDate = null,
                                    string buyerOrderLineID = "", string buyerOrderID = "", DateTime? buyerOrderDate = null,
                                    DateTime? billingPeriodStart = null, DateTime? billingPeriodEnd = null)
        {
            return AddTradeLineItem(lineID, name, netUnitPrice ?? throw new ArgumentNullException(nameof(netUnitPrice)), unitCode, description, unitQuantity, grossUnitPrice,
                                    billedQuantity, lineTotalAmount, taxType, categoryCode, taxPercent, comment, id, sellerAssignedID, buyerAssignedID,
                                    deliveryNoteID, deliveryNoteDate, buyerOrderLineID, buyerOrderID, buyerOrderDate, billingPeriodStart, billingPeriodEnd);
        } // !AddTradeLineItem()


        /// <summary>Adds a comment line. In 18.0.1 a call with two texts was ambiguous.</summary>
        public TradeLineItem AddTradeLineCommentItem(string lineID, string comment)
        {
            return AddTradeLineCommentItem(lineID, comment, "", "");
        } // !AddTradeLineCommentItem()


        /// <summary>Sets the totals. The total of the lines could be left out until 17.1.</summary>
        [Obsolete("The total of the lines is mandatory. Please use SetTotals() with a decimal as first value.")]
        public void SetTotals(decimal? lineTotalAmount = null, decimal? chargeTotalAmount = null,
                              decimal? allowanceTotalAmount = null, decimal? taxBasisAmount = null,
                              decimal? taxTotalAmount = null, decimal? grandTotalAmount = null,
                              decimal? totalPrepaidAmount = null, decimal? duePayableAmount = null,
                              decimal? roundingAmount = null)
        {
            SetTotals(lineTotalAmount.GetValueOrDefault(), chargeTotalAmount, allowanceTotalAmount, taxBasisAmount, taxTotalAmount, grandTotalAmount, totalPrepaidAmount, duePayableAmount, roundingAmount);
            this.LineTotalAmount = lineTotalAmount;
        } // !SetTotals()
    }


    public partial class TradeLineItem
    {
        /// <summary>The same value as NetQuantity (BT-149)</summary>
        [Obsolete("Please use NetQuantity instead.")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public decimal? UnitQuantity
        {
            get { return this.NetQuantity; }
            set { this.NetQuantity = value; }
        }


        /// <summary>Adds an allowance or a charge on the item price. As in 17.x, the reason code is only used for an allowance.</summary>
        [Obsolete("Please use AddTradeAllowance() or AddTradeCharge() instead.")]
        public TradeLineItem AddTradeAllowanceCharge(bool isDiscount, CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
                                                     string reason, AllowanceReasonCodes? reasonCode = null)
        {
            return isDiscount ? AddTradeAllowance(currency, basisAmount, actualAmount, reason, reasonCode)
                : AddTradeCharge(currency, basisAmount, actualAmount, reason);
        } // !AddTradeAllowanceCharge()


        /// <summary>Adds an allowance or a charge on the item price. As in 17.x, the reason code is only used for an allowance.</summary>
        [Obsolete("Please use AddTradeAllowance() or AddTradeCharge() instead.")]
        public TradeLineItem AddTradeAllowanceCharge(bool isDiscount, CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
                                                     decimal? chargePercentage, string reason, AllowanceReasonCodes? reasonCode = null)
        {
            return isDiscount ? AddTradeAllowance(currency, basisAmount, actualAmount, chargePercentage, reason, reasonCode)
                : AddTradeCharge(currency, basisAmount, actualAmount, chargePercentage, reason);
        } // !AddTradeAllowanceCharge()


        /// <summary>Adds an allowance or a charge on the total of the line. As in 17.x, the reason code is only used for an allowance.</summary>
        [Obsolete("Please use AddSpecifiedTradeAllowance() or AddSpecifiedTradeCharge() instead.")]
        public TradeLineItem AddSpecifiedTradeAllowanceCharge(bool isDiscount, CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
                                                              string reason, AllowanceReasonCodes? reasonCode = null)
        {
            return isDiscount ? AddSpecifiedTradeAllowance(currency, basisAmount, actualAmount, reason, reasonCode)
                : AddSpecifiedTradeCharge(currency, basisAmount, actualAmount, reason);
        } // !AddSpecifiedTradeAllowanceCharge()


        /// <summary>Adds an allowance or a charge on the total of the line. As in 17.x, the reason code is only used for an allowance.</summary>
        [Obsolete("Please use AddSpecifiedTradeAllowance() or AddSpecifiedTradeCharge() instead.")]
        public TradeLineItem AddSpecifiedTradeAllowanceCharge(bool isDiscount, CurrencyCodes currency, decimal? basisAmount, decimal actualAmount,
                                                              decimal? chargePercentage, string reason, AllowanceReasonCodes? reasonCode = null)
        {
            return isDiscount ? AddSpecifiedTradeAllowance(currency, basisAmount, actualAmount, chargePercentage, reason, reasonCode)
                : AddSpecifiedTradeCharge(currency, basisAmount, actualAmount, chargePercentage, reason);
        } // !AddSpecifiedTradeAllowanceCharge()


        /// <summary>All allowances and charges on the total of the line</summary>
        [Obsolete("Please use GetSpecifiedTradeAllowances() or GetSpecifiedTradeCharges() instead.")]
        public IList<AbstractTradeAllowanceCharge> GetSpecifiedTradeAllowanceCharges()
        {
            return this.SpecifiedTradeAllowanceCharges;
        } // !GetSpecifiedTradeAllowanceCharges()


        /// <summary>Sets a purchase order reference without the line of the order</summary>
        [Obsolete("Please use SetOrderReferencedDocument() with the line of the order (BT-132) as third value.")]
        public TradeLineItem SetOrderReferencedDocument(string orderReferencedId, DateTime? orderReferencedDate)
        {
            return SetOrderReferencedDocument(orderReferencedId, orderReferencedDate, null);
        } // !SetOrderReferencedDocument()


        /// <summary>Adds a document to the line. In 18.0.1 a call with these two values was ambiguous.</summary>
        public TradeLineItem AddAdditionalReferencedDocument(string id, AdditionalReferencedDocumentTypeCode typeCode)
        {
            return AddAdditionalReferencedDocument(id, typeCode, code: null);
        } // !AddAdditionalReferencedDocument()
    }


    public partial class InvoiceValidator
    {
        /// <summary>The messages of the validation, without the check for ZUGFeRD 1.0</summary>
        [Obsolete("Please use Validate(descriptor, version) instead. Its result also tells if the invoice is valid.")]
        public static List<string> Validate(InvoiceDescriptor descriptor)
        {
            return Validate(descriptor, ZUGFeRDVersion.Version23).Messages;
        } // !Validate()


        /// <summary>Prints the messages of the validation, without the check for ZUGFeRD 1.0</summary>
        [Obsolete("Please use ValidateAndPrint(descriptor, version, filename) instead.")]
        public static void ValidateAndPrint(InvoiceDescriptor descriptor, string filename = null)
        {
            ValidateAndPrint(descriptor, ZUGFeRDVersion.Version23, filename);
        } // !ValidateAndPrint()
    }
}
