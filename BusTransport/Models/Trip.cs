using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace BusTransport.Models
{
    public class Trip
    {
        public int Id { get; set; }
        [Required] public string Origin { get; set; } = string.Empty;
        [Required] public string Destination { get; set; } = string.Empty;
         public DateTime Schedule{ get; set; }

        [Precision(10, 2)]
        public decimal Fare { get; set; }

        public int AvailableSeats { get; set; } = 0;
    }
}
