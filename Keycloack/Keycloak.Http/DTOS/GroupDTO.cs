using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Keycloak.Http.DTOS
{
    public class GroupDTO
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Path { get; set; }
        public List<GroupDTO> SubGroups { get; set; }
    }
}
