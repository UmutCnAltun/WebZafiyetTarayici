var app = WebApplication.CreateBuilder(args).Build();

app.MapGet("/", (HttpContext c) =>
{
    c.Response.Cookies.Append("oturum", "123");
    return Results.Content("<form method='post'><input name='ad'></form>", "text/html");
});

app.Run();