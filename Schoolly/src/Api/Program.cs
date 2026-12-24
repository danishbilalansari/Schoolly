using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Schoolly.Api.Auth;
using Schoolly.Api.Middleware;
using Schoolly.Api.Tenancy;
using Schoolly.Analytics.Infrastructure;
using Schoolly.Attendance.Contracts;
using Schoolly.Attendance.Infrastructure;
using Schoolly.CampusOps.Infrastructure;
using Schoolly.Communication.Infrastructure;
using Schoolly.Exams.Infrastructure;
using Schoolly.Fees.Contracts;
using Schoolly.Fees.Infrastructure;
using Schoolly.HrPayroll.Infrastructure;
using Schoolly.Learning.Infrastructure;
using Schoolly.BuildingBlocks.Auth;
using Schoolly.BuildingBlocks.Common;
using Schoolly.BuildingBlocks.Messaging;
using Schoolly.BuildingBlocks.Tenancy;
using Schoolly.Identity.Contracts;
using Schoolly.Identity.Infrastructure;
using Schoolly.Students.Contracts;
using Schoolly.Students.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

builder.Services.AddScoped<TenantContext>();
builder.Services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
builder.Services.AddScoped<IDispatcher, Dispatcher>();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<LoginRateLimiter>();
builder.Services.AddSingleton<PermissionCacheService>();
builder.Services.AddSingleton<IAccessDecisionService, AccessDecisionService>();
builder.Services.AddScoped<SchoolProvisioningService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<CampusReadService>();
builder.Services.AddScoped<StudentService>();
builder.Services.AddScoped<AcademicStructureService>();
builder.Services.AddScoped<SetupWriteService>();
builder.Services.AddScoped<EnrollmentService>();
builder.Services.AddScoped<AttendanceService>();
builder.Services.AddScoped<LeaveRequestService>();
builder.Services.AddScoped<ExamService>();
builder.Services.AddScoped<FeeService>();
builder.Services.AddScoped<StaffReadService>();
builder.Services.AddScoped<LibraryService>();
builder.Services.AddScoped<CourseReadService>();
builder.Services.AddScoped<AnnouncementService>();
builder.Services.AddScoped<ApprovalReadService>();

var jwtSection = builder.Configuration.GetSection("Jwt");
var signingKey = jwtSection["SigningKey"];
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = !string.IsNullOrWhiteSpace(jwtSection["Issuer"]),
            ValidIssuer = jwtSection["Issuer"],
            ValidateAudience = !string.IsNullOrWhiteSpace(jwtSection["Audience"]),
            ValidAudience = jwtSection["Audience"],
            ValidateLifetime = true,
            ValidateIssuerSigningKey = !string.IsNullOrWhiteSpace(signingKey),
            IssuerSigningKey = string.IsNullOrWhiteSpace(signingKey)
                ? null
                : new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins("http://localhost:5180")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseCors();

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<TenantContextMiddleware>();

app.MapHealthChecks("/health");

var api = app.MapGroup("/api/v1");

api.MapGet("/system/info", () => Results.Ok(new
{
    name = "Schoolly API",
    runtime = ".NET 9",
    architecture = "Modular Monolith",
    tenancy = "school_id + campus_id (RLS fail-closed)"
})).WithName("GetSystemInfo");

api.MapGet("/auth/me", (ITenantContext tenant) =>
{
    if (!tenant.IsResolved)
    {
        return Results.Unauthorized();
    }

    return Results.Ok(new
    {
        schoolId = tenant.SchoolId,
        userId = tenant.UserId,
        allCampuses = tenant.AllCampuses,
        campusScope = tenant.CampusScopeValue,
    });
}).WithName("GetCurrentUser");

api.MapPost("/auth/login", async (
    LoginRequest request,
    AuthService auth,
    LoginRateLimiter rateLimiter,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var limitKey = request.Email.Trim().ToLowerInvariant();
    if (rateLimiter.IsLockedOut(limitKey))
    {
        return Results.Problem(
            title: "Too many failed sign-in attempts. Please try again later.",
            statusCode: StatusCodes.Status429TooManyRequests);
    }

    var connString = configuration.GetConnectionString("Default");
    var key = configuration["Jwt:SigningKey"];
    var issuer = configuration["Jwt:Issuer"] ?? "schoolly";
    var audience = configuration["Jwt:Audience"] ?? "schoolly-web";

    if (string.IsNullOrWhiteSpace(connString) || string.IsNullOrWhiteSpace(key))
    {
        return Results.Problem(
            title: "Authentication is not configured.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    try
    {
        await using var conn = new NpgsqlConnection(connString);
        await conn.OpenAsync(ct);

        var response = await auth.LoginAsync(conn, request, key, issuer, audience, ct);
        if (response is null)
        {
            rateLimiter.RecordFailure(limitKey);
            return Results.Unauthorized();
        }

        rateLimiter.Reset(limitKey);
        return Results.Ok(response);
    }
    catch (NpgsqlException)
    {
        return Results.Problem(
            title: "Database service is currently unavailable.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).WithName("Login");

api.MapPost("/auth/refresh", async (
    RefreshTokenRequest request,
    AuthService auth,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    var key = configuration["Jwt:SigningKey"];
    var issuer = configuration["Jwt:Issuer"] ?? "schoolly";
    var audience = configuration["Jwt:Audience"] ?? "schoolly-web";

    if (string.IsNullOrWhiteSpace(connString) || string.IsNullOrWhiteSpace(key))
    {
        return Results.Problem(
            title: "Authentication is not configured.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);

    var response = await auth.RotateRefreshTokenAsync(conn, request.RefreshToken, key, issuer, audience, cancellationToken: ct);
    return response is null ? Results.Unauthorized() : Results.Ok(response);
}).WithName("RefreshToken");

api.MapPost("/auth/switch-school", async (
    SwitchSchoolRequest request,
    AuthService auth,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    var key = configuration["Jwt:SigningKey"];
    var issuer = configuration["Jwt:Issuer"] ?? "schoolly";
    var audience = configuration["Jwt:Audience"] ?? "schoolly-web";

    if (string.IsNullOrWhiteSpace(connString) || string.IsNullOrWhiteSpace(key))
        return Results.Problem(title: "Authentication is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

    if (string.IsNullOrWhiteSpace(request.RefreshToken))
        return Results.BadRequest(new { error = "refresh_token_required" });

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);

    var response = await auth.RotateRefreshTokenAsync(conn, request.RefreshToken, key, issuer, audience, request.SchoolId, ct);
    return response is null ? Results.Unauthorized() : Results.Ok(response);
}).WithName("SwitchSchool");

api.MapPost("/platform/schools", async (
    SchoolProvisioningRequest request,
    SchoolProvisioningService provisioning,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
    {
        return Results.Problem(
            title: "Database connection not configured.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);

    var result = await provisioning.ProvisionAsync(conn, request, ct);
    return Results.Created($"/api/v1/platform/schools/{result.SchoolId}", result);
})
.RequireAuthorization()
.RequirePermission(Permissions.AdminSettingsManage)
.WithName("ProvisionSchool");

api.MapGet("/campuses", async (
    CampusReadService campuses,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
    {
        return Results.Problem(
            title: "Database connection not configured.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);

    var items = await campuses.ListAsync(conn, ct);
    return Results.Ok(items);
})
.RequireAuthorization()
.RequirePermission(Permissions.AdminBranchesView)
.WithName("ListCampuses");

api.MapGet("/students", async (
    StudentService students,
    IConfiguration configuration,
    int? limit,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
    {
        return Results.Problem(
            title: "Database connection not configured.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);

    var items = await students.ListAsync(conn, limit ?? 50, ct);
    return Results.Ok(items);
})
.RequireAuthorization()
.RequirePermission(Permissions.StudentsProfileView)
.WithName("ListStudents");

api.MapPost("/students", async (
    CreateStudentRequest request,
    StudentService students,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
    {
        return Results.Problem(
            title: "Database connection not configured.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);

    var created = await students.CreateAsync(conn, request, ct);
    return Results.Created($"/api/v1/students/{created.Id}", created);
})
.RequireAuthorization()
.RequirePermission(Permissions.StudentsProfileCreate)
.WithName("CreateStudent");

api.MapGet("/academic-years", async (
    AcademicStructureService academics,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
        return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);
    return Results.Ok(await academics.ListAcademicYearsAsync(conn, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.AcademicsTimetableView)
.WithName("ListAcademicYears");

api.MapGet("/classes", async (
    AcademicStructureService academics,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
        return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);
    return Results.Ok(await academics.ListClassesAsync(conn, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.AcademicsTimetableView)
.WithName("ListClasses");

api.MapGet("/sections", async (
    AcademicStructureService academics,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
        return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);
    return Results.Ok(await academics.ListSectionsAsync(conn, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.AcademicsTimetableView)
.WithName("ListSections");

api.MapGet("/enrollments", async (
    EnrollmentService enrollments,
    IConfiguration configuration,
    Guid? academicYearId,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
        return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);
    return Results.Ok(await enrollments.ListAsync(conn, academicYearId, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.StudentsProfileView)
.WithName("ListEnrollments");

api.MapPost("/enrollments", async (
    EnrollStudentRequest request,
    EnrollmentService enrollments,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
        return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);

    var created = await enrollments.EnrollAsync(conn, request, ct);
    return Results.Created($"/api/v1/enrollments/{created.Id}", created);
})
.RequireAuthorization()
.RequirePermission(Permissions.StudentsProfileCreate)
.WithName("EnrollStudent");

api.MapGet("/attendance", async (
    DateOnly date,
    AttendanceService attendance,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
        return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);

    return Results.Ok(await attendance.ListByDateAsync(conn, date, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.AttendanceStudentView)
.WithName("ListAttendanceByDate");

api.MapPost("/attendance/mark", async (
    MarkAttendanceBatchRequest request,
    AttendanceService attendance,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
        return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);

    var result = await attendance.MarkBatchAsync(conn, request, ct);
    return Results.Ok(result);
})
.RequireAuthorization()
.RequirePermission(Permissions.AttendanceStudentMark)
.WithName("MarkAttendanceBatch");

api.MapGet("/exams", async (
    ExamService exams,
    IConfiguration configuration,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
        return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);
    return Results.Ok(await exams.ListExamsAsync(conn, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.ExamsMarksView)
.WithName("ListExams");

api.MapGet("/invoices", async (
    FeeService fees,
    IConfiguration configuration,
    int? limit,
    CancellationToken ct) =>
{
    var connString = configuration.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connString))
        return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync(ct);
    return Results.Ok(await fees.ListInvoicesAsync(conn, limit ?? 100, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.FeesInvoicesView)
.WithName("ListInvoices");

api.MapGet("/admin/roles", async (AdminService admin, IConfiguration cfg, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    return Results.Ok(await admin.ListRolesAsync(conn, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.AdminRolesManage)
.WithName("ListRoles");

api.MapGet("/admin/audit-logs", async (AdminService admin, IConfiguration cfg, int? limit, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    return Results.Ok(await admin.ListAuditLogsAsync(conn, limit ?? 100, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.AdminAuditView)
.WithName("ListAuditLogs");

api.MapPost("/campuses", async (CreateCampusRequest req, SetupWriteService svc, IConfiguration cfg, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    var created = await svc.CreateCampusAsync(conn, req, ct);
    return Results.Created($"/api/v1/campuses/{created.Id}", created);
})
.RequireAuthorization()
.RequirePermission(Permissions.AdminBranchesManage)
.WithName("CreateCampus");

api.MapPost("/academic-years", async (CreateAcademicYearRequest req, SetupWriteService svc, IConfiguration cfg, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    var created = await svc.CreateAcademicYearAsync(conn, req, ct);
    return Results.Created($"/api/v1/academic-years/{created.Id}", created);
})
.RequireAuthorization()
.RequirePermission(Permissions.AdminSettingsManage)
.WithName("CreateAcademicYear");

api.MapPost("/classes", async (CreateClassRequest req, SetupWriteService svc, IConfiguration cfg, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    var created = await svc.CreateClassAsync(conn, req, ct);
    return Results.Created($"/api/v1/classes/{created.Id}", created);
})
.RequireAuthorization()
.RequirePermission(Permissions.AdminSettingsManage)
.WithName("CreateClass");

api.MapPost("/sections", async (CreateSectionRequest req, SetupWriteService svc, IConfiguration cfg, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    var created = await svc.CreateSectionAsync(conn, req, ct);
    return Results.Created($"/api/v1/sections/{created.Id}", created);
})
.RequireAuthorization()
.RequirePermission(Permissions.AdminSettingsManage)
.WithName("CreateSection");

api.MapGet("/leave-requests", async (LeaveRequestService leaves, IConfiguration cfg, int? limit, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    return Results.Ok(await leaves.ListAsync(conn, limit ?? 100, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.AttendanceStudentView)
.WithName("ListLeaveRequests");

api.MapPost("/leave-requests", async (CreateLeaveRequest req, LeaveRequestService leaves, IConfiguration cfg, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    var created = await leaves.CreateAsync(conn, req, ct);
    return Results.Created($"/api/v1/leave-requests/{created.Id}", created);
})
.RequireAuthorization()
.RequirePermission(Permissions.AttendanceStudentMark)
.WithName("CreateLeaveRequest");

api.MapPost("/exams/{id:guid}/publish", async (Guid id, ExamService exams, IConfiguration cfg, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    return await exams.PublishExamAsync(conn, id, ct) ? Results.NoContent() : Results.NotFound();
})
.RequireAuthorization()
.RequirePermission(Permissions.ExamsResultsPublish)
.WithName("PublishExam");

api.MapPost("/invoices", async (IssueInvoiceRequest req, FeeService fees, IConfiguration cfg, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    var created = await fees.IssueInvoiceAsync(conn, req, ct);
    return Results.Created($"/api/v1/invoices/{created.Id}", created);
})
.RequireAuthorization()
.RequirePermission(Permissions.FeesInvoicesGenerate)
.WithName("IssueInvoice");

api.MapGet("/staff", async (StaffReadService staff, IConfiguration cfg, int? limit, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    return Results.Ok(await staff.ListAsync(conn, limit ?? 100, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.HrStaffView)
.WithName("ListStaff");

api.MapGet("/books", async (LibraryService library, IConfiguration cfg, int? limit, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    return Results.Ok(await library.ListBooksAsync(conn, limit ?? 100, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.LibraryCatalogueView)
.WithName("ListBooks");

api.MapGet("/courses", async (CourseReadService courses, IConfiguration cfg, int? limit, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    return Results.Ok(await courses.ListCoursesAsync(conn, limit ?? 100, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.LmsCoursesView)
.WithName("ListCourses");

api.MapGet("/announcements", async (AnnouncementService announcements, IConfiguration cfg, int? limit, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    return Results.Ok(await announcements.ListAsync(conn, limit ?? 50, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.CommunicationAnnouncementsView)
.WithName("ListAnnouncements");

api.MapGet("/approvals", async (ApprovalReadService approvals, IConfiguration cfg, int? limit, CancellationToken ct) =>
{
    var cs = cfg.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(cs)) return Results.Problem(title: "Database connection not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    await using var conn = new NpgsqlConnection(cs);
    await conn.OpenAsync(ct);
    return Results.Ok(await approvals.ListAsync(conn, limit ?? 100, ct));
})
.RequireAuthorization()
.RequirePermission(Permissions.WorkflowRequestsView)
.WithName("ListApprovals");

app.Run();
