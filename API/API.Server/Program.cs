using DAL;
using ShiftMaster.DAL;
using System;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowClient", policy =>
    {
        policy.WithOrigins("https://localhost:7085", "http://localhost:5085")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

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
builder.Services.AddScoped<ShiftDal>(sp => new ShiftDal(connStr));
builder.Services.AddScoped<BranchDal>(sp => new BranchDal(connStr));
builder.Services.AddScoped<ScheduleAssignmentDal>(sp => new ScheduleAssignmentDal(connStr));
builder.Services.AddScoped<DepartmentDal>(sp => new DepartmentDal(connStr));
builder.Services.AddScoped<SalaryDal>(sp => new SalaryDal(connStr));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("AllowClient");
app.UseAuthorization();
app.MapControllers();

app.Run();