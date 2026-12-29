
using System;
using System.ComponentModel.DataAnnotations;

namespace HomeService.Frontend.Models
{
    public class BookingInput
    {
        public int ServiceId { get; set; }

        public string ServiceName { get; set; } = string.Empty;

        public decimal ServicePrice { get; set; }

        [Required]
        public string Address { get; set; } = string.Empty;

        public DateTime Date { get; set; }

        public string Time { get; set; } = "07:00 AM";

        public string? Instructions { get; set; }
    }
}
