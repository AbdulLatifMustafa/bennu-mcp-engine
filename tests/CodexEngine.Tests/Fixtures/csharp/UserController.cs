using System;

namespace WebApp.Controllers
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class ApiControllerAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class RouteAttribute : Attribute
    {
        public RouteAttribute(string template) { }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public class HttpPostAttribute : Attribute
    {
        public HttpPostAttribute(string template) { }
    }

    [AttributeUsage(AttributeTargets.Parameter)]
    public class FromBodyAttribute : Attribute { }

    public class UserRequest
    {
        public string Name { get; set; } = string.Empty;
    }

    [ApiController]
    [Route("api/[controller]")]
    public class UserController
    {
        [HttpPost("/api/users")]
        public string Create([FromBody] UserRequest request)
        {
            string sql = "INSERT INTO Users (Name) VALUES ('" + request.Name + "')";
            return sql;
        }
    }
}
