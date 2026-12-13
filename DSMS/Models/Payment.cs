
using System;

namespace DSMS.Models
{
    public class Payment
    {
        public int PaymentId { get; set; }

        public int EnrollmentId { get; set; }

        public decimal Amount { get; set; }

        public string PaymentMethod { get; set; }

        public string ReferenceNumber { get; set; }

        public DateTime PaymentDate { get; set; }

        public int ReceivedByUserId { get; set; }

        // Display properties for the UI

        public string StudentName { get; set; }

        public string StudentNIC { get; set; }

        public string PackageName { get; set; }

        public string ReceivedByName { get; set; }

        public string ReceiptNumber
        {
            get
            {
                return "PAY-" + PaymentId.ToString("D6");
            }
        }
    }
}
