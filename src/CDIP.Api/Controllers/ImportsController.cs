using CDIP.Application.Features.Imports.Create;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using CDIP.Application.Abstractions.Persistence;
using CDIP.Domain.Enums;

namespace CDIP.Api.Controllers;

[ApiController]
[Route("api/imports")]
public sealed class ImportsController : ControllerBase
{
    private readonly CreateImportHandler _createImportHandler;
    private readonly long _maxFileSizeBytes;

    public ImportsController(
        CreateImportHandler createImportHandler,
        IConfiguration configuration)
    {
        _createImportHandler = createImportHandler;

        _maxFileSizeBytes = configuration.GetValue<long>(
            "FileStorage:MaxFileSizeBytes");
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(
        typeof(CreateImportResult),
        StatusCodes.Status202Accepted)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CreateImportResult>> UploadAsync(
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid file",
                detail: "A non-empty CSV file is required.");
        }

        if (Request.Form.Files.Count != 1)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid file count",
                detail: "Exactly one file must be uploaded.");
        }

        if (file.Length > _maxFileSizeBytes)
        {
            return Problem(
                statusCode: StatusCodes.Status413PayloadTooLarge,
                title: "File is too large",
                detail: "File size exceeds the allowed limit.");
        }

        await using var stream = file.OpenReadStream();

        var command = new CreateImportCommand(
            FileName: file.FileName,
            Content: stream);

        try
        {
            var result = await _createImportHandler.HandleAsync(
                command,
                cancellationToken);

            if (result.IsDuplicateUpload)
            {
                return Ok(result);
            }

            return AcceptedAtAction(
            nameof(GetById),
            new { id = result.ImportJobId },
            result);
        }
        catch (ArgumentException exception)
            when (exception.ParamName == "fileName")
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid file name",
                detail: exception.Message);
        }
        catch (InvalidDataException)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid file",
                detail: "The uploaded file could not be accepted.");
        }
    }


    [HttpGet]
    public async Task<IActionResult> GetImports(
    [FromServices] IImportQueries queries,
    CancellationToken cancellationToken,

    [FromQuery, Range(1, 1_000_000)]
    int page = 1,

    [FromQuery, Range(1, 100)]
    int pageSize = 20,

    [FromQuery]
    ImportJobStatus? status = null)
    {
        if (status.HasValue &&
            !Enum.IsDefined(status.Value))
        {
            return BadRequest("Invalid import status.");
        }

        var result = await queries.GetPageAsync(
            page,
            pageSize,
            status,
            cancellationToken);

        return Ok(result);
    }


    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
    Guid id,
    [FromServices] IImportQueries queries,
    CancellationToken cancellationToken)
    {
        var result = await queries.GetByIdAsync(
            id,
            cancellationToken);

        if (result is null)
        {
            return NotFound();
        }

        return Ok(result);
    }

    [HttpGet("{id:guid}/errors")]
    public async Task<IActionResult> GetErrors(
    Guid id,
    [FromServices] IImportQueries queries,
    CancellationToken cancellationToken,

    [FromQuery, Range(1, 1_000_000)]
    int page = 1,

    [FromQuery, Range(1, 100)]
    int pageSize = 20,

    [FromQuery]
    ImportErrorType? errorType = null)
    {
        if (errorType.HasValue &&
            !Enum.IsDefined(errorType.Value))
        {
            return BadRequest("Invalid error type.");
        }

        var result = await queries.GetErrorsAsync(
            id,
            page,
            pageSize,
            errorType,
            cancellationToken);

        if (result is null)
        {
            return NotFound();
        }

        Response.Headers["Cache-Control"] = "no-store";

        return Ok(result);
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(
    [FromServices] IImportQueries queries,
    CancellationToken cancellationToken)
    {
        var result = await queries.GetSummaryAsync(
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id:guid}/errors/export")]
    public async Task<IActionResult> ExportErrors(
    Guid id,
    [FromServices] IImportQueries queries,
    CancellationToken cancellationToken)
    {
        var job = await queries.GetByIdAsync(
            id,
            cancellationToken);

        if (job is null)
        {
            return NotFound();
        }

        Response.ContentType = "text/csv; charset=utf-8";

        Response.Headers["Content-Disposition"] =
            $"attachment; filename=\"{job.ProcessNumber}-errors.csv\"";

        Response.Headers["Cache-Control"] = "no-store";

        await queries.ExportErrorsAsync(
            id,
            Response.Body,
            cancellationToken);

        return new EmptyResult();
    }
}