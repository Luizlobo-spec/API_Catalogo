using APICatalogo.Context;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace APICatalogo.Repositories;

public class Repository<T> : IRepository<T> where T : class
{
    protected readonly AppDbContext _context;

    public Repository(AppDbContext context)
    {
        _context = context;
    }
    public async Task<IEnumerable<T>> GetAllAsync()
    {
        return await _context.Set<T>().AsNoTracking().ToListAsync();
    }

    public async Task<T?> GetAsync(Expression<Func<T, bool>> predicate)
    {
        return await _context.Set<T>().FirstOrDefaultAsync(predicate);
    }

    public T Create(T entity)
    {
        _context.Set<T>().Add(entity);
        _context.SaveChanges();
        return entity;
    }
    public T Update(T entity)
    {
        _context.Set<T>().Update(entity);
        _context.SaveChanges();
        return entity;
    }

    public T Delete(T entity)
    {
        _context.Set<T>().Remove(entity);
        _context.SaveChanges();
        return entity;
    }
    public IEnumerable<T> GetAll()
    {
        // Adiciona um delay de 3 segundos
        // Ele é sincrono e bloqueia a thread
        // Usar Task.Delay seria mais indicado
        System.Threading.Thread.Sleep(3000);
        return _context.Set<T>().ToList();
    }

    public T? Get(Expression<Func<T, bool>> predicate)
    {
        // Adiciona um delay de 3 segundos
        // Ele é sincrono e bloqueia a thread
        // Usar Task.Delay seria mais indicado
        System.Threading.Thread.Sleep(3000);
        return _context.Set<T>().FirstOrDefault(predicate);
    }
}