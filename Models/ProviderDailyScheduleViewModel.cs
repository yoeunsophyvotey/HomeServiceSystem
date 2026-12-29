
using System;
using System.Collections.Generic;

namespace HomeServiceBooking.Models
{
    public class ProviderDailyScheduleViewModel
    {
        public int ProviderID { get; set; }

        public string ProviderName { get; set; } = string.Empty;

        public DateTime SelectedDate { get; set; }

        public bool IsOnApprovedLeave { get; set; }

        public List<ProviderDailySlotViewModel> Slots { get; set; }
            = new List<ProviderDailySlotViewModel>();
    }

    public class ProviderDailySlotViewModel
    {
        public TimeSpan StartTime { get; set; }

        public TimeSpan EndTime { get; set; }

        public string Status { get; set; } = "Available";

        public string BookingStatus { get; set; } = string.Empty;
    }
}
