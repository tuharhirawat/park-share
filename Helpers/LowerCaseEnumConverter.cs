using System.Text.Json;
using System.Text.Json.Serialization;

namespace ParkMitra_BE.Helpers
{
    public class LowerCaseEnumConverter : JsonStringEnumConverter
    {
        public LowerCaseEnumConverter() : base(JsonNamingPolicy.CamelCase) { }
    }
}