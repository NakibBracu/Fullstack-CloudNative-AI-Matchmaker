using System.ComponentModel.DataAnnotations;

namespace API.Entities
{
    public class Group (string name)
    {
        [Key]
        public string Name { get; set; } = name;
        // navigation property for the connections in this group
        public ICollection<Connection> Connections { get; set; } = [];
    }
}
