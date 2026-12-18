using DocumentIntelligence.Api;
using DocumentIntelligence.Api.Endpoints;
using DocumentIntelligence.Application;
using DocumentIntelligence.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapDocumentEndpoints();
app.MapSearchEndpoints();
app.MapCategoryEndpoints();

app.Run();
