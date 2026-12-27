using Newtonsoft.Json;
using API_Catalogo.DTOs.Mappings;
using API_Catalogo.Filters;
using API_Catalogo.Models;
using API_Catalogo.Pagination;
using API_Catalogo.Repositories;
using APICatalogo.Context;
using APICatalogo.DTOs;
using APICatalogo.Pagination;
using APICatalogo.Repositories;
using APICatalogo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json;
using System.Text.Json.Serialization;
using X.PagedList;

namespace API_Catalogo.Controllers
{
    [EnableCors("OrigensComAcessoPermitido")]
    [Route("[controller]")]
    [ApiController]
    [EnableRateLimiting("fixedwindow")]
    [Produces("application/json")]
    public class CategoriasController : ControllerBase
    {
        private readonly IUnitOfWork _uof;
        private readonly ICategoriaRepository _categoriaRepository;
        private readonly ILogger<CategoriasController> _logger;
        private readonly IMemoryCache _cache;
        private const string CacheCategoriasKey = "CacheCategorias";

        public CategoriasController(IUnitOfWork uof,
            ILogger<CategoriasController> logger, IMemoryCache cache,
            ICategoriaRepository categoriaRepository)
        {
            _logger = logger;
            _uof = uof;
            _cache = cache;
            _categoriaRepository = categoriaRepository;
        }
        [HttpGet]
        public ActionResult<IEnumerable<Categoria>> Get()
        {
            if (!_cache.TryGetValue(CacheCategoriasKey, out IEnumerable<Categoria>? categorias))
            {
                categorias = _categoriaRepository.GetAll();

                // Executa este bloco SE categorias for nulo OU
                // SE categorias não tiver nenhum elemento.
                if (categorias is null || !categorias.Any())
                {
                    _logger.LogWarning("Não existem categorias ... ");
                    return NotFound("Não existem categorias ... ");
                }
                SetCache(CacheCategoriasKey, categorias);
            }
            return Ok(categorias);
        }

        /// <summary>
        /// Obtem uma lista de objetos Categoria
        /// </summary>
        /// <returns>Uma lista de objetos Categoria</returns>
        [HttpGet("Anterior")]
        [DisableRateLimiting]
        public async Task<ActionResult<IEnumerable<CategoriaDTO>>> GetAnterior()
        {
            var categorias = await _uof.CategoriaRepository.GetAllAsync();

            if (categorias is null)
                return NotFound("Não existem categorias...");

            var categoriasDto = categorias.ToCategoriaDTOList();

            return Ok(categoriasDto);
        }
        [HttpGet("pagination")]
        public async Task<ActionResult<IEnumerable<CategoriaDTO>>> Get([FromQuery]
                               CategoriasParameters categoriasParameters)
        {
            var categorias = await _uof.CategoriaRepository.GetCategoriasAsync(categoriasParameters);

            return ObterCategorias(categorias);
        }
        [HttpGet("filter/nome/pagination")]
        public async Task<ActionResult<IEnumerable<CategoriaDTO>>> GetCategoriasFiltradas(
                                   [FromQuery] CategoriasFiltroNome categoriasFiltro)
        {
            var categoriasFiltradas = await _uof.CategoriaRepository
                                                .GetCategoriasFiltroNomeAsync(categoriasFiltro);

            return ObterCategorias(categoriasFiltradas);
        }
        private ActionResult<IEnumerable<CategoriaDTO>> ObterCategorias(IPagedList<Categoria> categorias)
        {
            var metadata = new
            {
                categorias.Count,
                categorias.PageSize,
                categorias.PageCount,
                categorias.TotalItemCount,
                categorias.HasNextPage,
                categorias.HasPreviousPage
            };
            Response.Headers.Append("X-Pagination", JsonConvert.SerializeObject(metadata));

            var categoriasDto = categorias.ToCategoriaDTOList();

            return Ok(categoriasDto);
        }

        [DisableCors]
        [HttpGet("{id:int}", Name = "ObterCategoria2")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<CategoriaDTO>> GetAnterior(int id)
        {
            var categoria = await _uof.CategoriaRepository.GetAsync(c => c.CategoriaId == id);

            if (categoria is null)
            {
                _logger.LogWarning($"Categoria com id= {id} não encontrada...");
                return NotFound($"Categoria com id= {id} não encontrada...");
            }

            var categoriaDto = categoria.ToCategoriaDTO();

            return Ok(categoriaDto);
        }


        [HttpGet("{id:int}", Name = "ObterCategoria")]
        public ActionResult<Categoria> Get(int id)
        {
            var CacheCategoriaKey = $"CacheCategoria_{id}";

            if (!_cache.TryGetValue(CacheCategoriaKey, out Categoria? categoria))
            {
                categoria = _categoriaRepository.Get(c => c.CategoriaId == id);

                if (categoria is not null)
                {
                    var cacheOptions = new MemoryCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30),
                        SlidingExpiration = TimeSpan.FromSeconds(15),
                        Priority = CacheItemPriority.High
                    };
                    _cache.Set(CacheCategoriaKey, categoria, cacheOptions);
                }
                else
                {
                    _logger.LogWarning($"Categoria com id= {id} não encontrada ... ");
                    return NotFound($"Categoria com id= {id} não encontrada ... ");
                }
            }
            return Ok(categoria);
        }
        [HttpPost ("1")]
        public async Task<ActionResult<CategoriaDTO>> Post(CategoriaDTO categoriaDto)
        {
            if (categoriaDto is null)
            {
                _logger.LogWarning($"Dados inválidos...");
                return BadRequest("Dados inválidos");
            }

            var categoria = categoriaDto.ToCategoria();

            var categoriaCriada = _uof.CategoriaRepository.Create(categoria);
            await _uof.CommitAsync();

            var novaCategoriaDto = categoriaCriada.ToCategoriaDTO();

            return new CreatedAtRouteResult("ObterCategoria",
                new { id = novaCategoriaDto.CategoriaId },
                novaCategoriaDto);
        }

        [HttpPost]
        public ActionResult Post(Categoria categoria)
        {
            if (categoria is null)
            {
                _logger.LogWarning($"Dados inválidos ... ");
                return BadRequest("Dados inválidos");
            }

            var categoriaCriada = _categoriaRepository.Create(categoria);

            _cache.Remove(CacheCategoriasKey);

            var cacheKey = $"CacheCategoria_{categoriaCriada.CategoriaId}";

            var cacheOptions = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30),
                SlidingExpiration = TimeSpan.FromSeconds(15),
                Priority = CacheItemPriority.High
            };

            _cache.Set(cacheKey, categoriaCriada, cacheOptions);

            return new CreatedAtRouteResult("ObterCategoria",
                new { id = categoriaCriada.CategoriaId },
                categoriaCriada);
        }

        [HttpPut("1{id:int}")]
        public async Task<ActionResult<CategoriaDTO>> Put(int id, CategoriaDTO categoriaDto)
        {
            if (id != categoriaDto.CategoriaId)
            {
                _logger.LogWarning($"Dados inválidos...");
                return BadRequest("Dados inválidos");
            }

            var categoria = categoriaDto.ToCategoria();

            var categoriaAtualizada = _uof.CategoriaRepository.Update(categoria);
            await _uof.CommitAsync();

            var categoriaAtualizadaDto = categoriaAtualizada.ToCategoriaDTO();

            return Ok(categoriaAtualizadaDto);
        }

        [HttpPut("{id:int}")]
        public ActionResult Put(int id, Categoria categoria)
        {
            if (id <= 0 || categoria is null || id != categoria?.CategoriaId)
            {
                _logger.LogWarning("Dados inconsistentes ... ");
                return BadRequest("Dados inconsistentes");
            }

            var categoriaAtualizada = _categoriaRepository.Update(categoria);

            _cache.Set($"CacheCategoria_{id}", categoriaAtualizada, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30),
                SlidingExpiration = TimeSpan.FromSeconds(15),
                Priority = CacheItemPriority.High
            });

            _cache.Remove(CacheCategoriasKey);

            return Ok(categoriaAtualizada);
        }

        [HttpDelete("1{id:int}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<ActionResult<CategoriaDTO>> DeleteAnterior(int id)
        {
            var categoria = await _uof.CategoriaRepository.GetAsync(c => c.CategoriaId == id);

            if (categoria is null)
            {
                _logger.LogWarning($"Categoria com id={id} não encontrada...");
                return NotFound($"Categoria com id={id} não encontrada...");
            }

            var categoriaExcluida = _uof.CategoriaRepository.Delete(categoria);
            await _uof.CommitAsync();

            var categoriaExcluidaDto = categoriaExcluida.ToCategoriaDTO();

            return Ok(categoriaExcluidaDto);
        }

        [HttpDelete("{id:int}")]
        public ActionResult Delete(int id)
        {
            var categoria = _categoriaRepository.Get(c => c.CategoriaId == id);

            if (categoria is null)
            {
                _logger.LogWarning($"Categoria com id={id} não encontrada ... ");
                return NotFound($"Categoria com id={id} não encontrada ... ");
            }

            var categoriaExcluida = _categoriaRepository.Delete(categoria);

            _cache.Remove($"CacheCategoria_{id}");
            _cache.Remove(CacheCategoriasKey);

            return Ok(categoriaExcluida);
        }

        private string GetCategoriaCacheKey(int id) => $"CacheCategoria_{id}";

        private void SetCache<T>(string key, T data)
        {
            var cacheOptions = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30),
                SlidingExpiration = TimeSpan.FromSeconds(15),
                Priority = CacheItemPriority.High
            };
            _cache.Set(key, data, cacheOptions);
        }

        private void InvalidateCacheAfterChange(int id, Categoria? categoria = null)
        {
            _cache.Remove(CacheCategoriasKey);
            _cache.Remove(GetCategoriaCacheKey(id));

            if (categoria != null)
            {
                SetCache(GetCategoriaCacheKey(id), categoria);
            }
        }

    }
}
