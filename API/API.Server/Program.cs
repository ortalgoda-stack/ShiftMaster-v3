using System;
using DAL;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// הגדרת CORS שמאפשרת ל-Blazor Client לפנות ל-API
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowClient", policy =>
    {
        policy.WithOrigins("https://localhost:7085", "http://localhost:5085")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// שליפת מחרוזת החיבור ואתחול בסיס הנתונים עם טיפול בשגיאות חיבור
string connStr = builder.Configuration.GetConnectionString("DefaultConnection")!;
try
{
    var dbInitializer = new DatabaseInitializer(connStr);
    dbInitializer.Initialize();
}
catch (Exception ex)
{
    Console.WriteLine($"[DB] Database connection failed: {ex.Message}");
    throw;
}

// רישום שכבת ה-DAL להזרקה (Dependency Injection)
builder.Services.AddScoped<userDal>(sp => new userDal(connStr));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// הפעלת מדיניות ה-CORS
app.UseCors("AllowClient");

app.UseAuthorization();
app.MapControllers();

app.Run();