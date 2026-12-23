using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
namespace MyKicksBuddy.Controllers;
[Authorize(Roles = "admin")]
public class CmsController : Controller {
 private readonly IWebHostEnvironment env;
 private static readonly SemaphoreSlim Gate = new(1,1);
 public CmsController(IWebHostEnvironment environment) => env=environment;
 private string FilePath => Path.Combine(env.ContentRootPath,"App_Data","landing.json");
 public IActionResult Index()=>View();
 [AllowAnonymous,HttpGet] public async Task<IActionResult> Content(){ await Gate.WaitAsync(); try{return System.IO.File.Exists(FilePath)? Content(await System.IO.File.ReadAllTextAsync(FilePath),"application/json"):Json(new {});}finally{Gate.Release();}}
 [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(3000000)] public async Task<IActionResult> Publish([FromBody] JsonElement data){if(data.ValueKind!=JsonValueKind.Object)return BadRequest();await Gate.WaitAsync();try{Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);await System.IO.File.WriteAllTextAsync(FilePath+".tmp",data.GetRawText());System.IO.File.Move(FilePath+".tmp",FilePath,true);return Ok();}finally{Gate.Release();}}
}
