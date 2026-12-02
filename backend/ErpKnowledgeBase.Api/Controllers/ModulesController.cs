
using ErpKnowledgeBase.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ErpKnowledgeBase.Api.Controllers;

[ApiController]
[Route("api/modules")]
[Authorize(Policy = "ActiveStaffRole")]
public class ModulesController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;

    public ModulesController(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // GET: /api/modules
    [HttpGet]
    public async Task<IActionResult> GetModules()
    {
        var modules = await _dbContext.Modules
            .AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.Name)
            .Select(m => new
            {
                m.ModuleId,
                m.Name,
                m.ArabicName
            })
            .ToListAsync();

        return Ok(modules);
    }
}
