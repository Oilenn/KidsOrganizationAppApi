using System.ComponentModel.DataAnnotations;
using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Repository.Interface;
using Microsoft.EntityFrameworkCore;

namespace KidsOrganizationApp.Repository
{
    public class EventRepository : IEventRepository
    {
        private readonly AppDbContext _context;

        public EventRepository(AppDbContext context)
        {
            _context = context;
        }

        public void Add(Event eventEntity)
        {
            _context.Events.Add(eventEntity);
            _context.SaveChanges();
        }

        public async Task AddAsync(Event eventEntity, CancellationToken cancellationToken = default)
        {
            using var operation = await _context.EnterOperationAsync(cancellationToken);

            _context.Events.Add(eventEntity);
            await _context.SaveChangesAsync(cancellationToken);
        }

        public List<Event> GetAll()
        {
            return _context.Events
                .Include(e => e.Documents)
                .ToList();
        }

        public async Task<List<Event>> GetPageAsync(EventQuery query, CancellationToken cancellationToken)
        {
            using var operation = await _context.EnterOperationAsync(cancellationToken);

            if (query.From >= query.To)
                throw new ValidationException("Начало периода должно быть раньше конца.");

            var items = _context.Events.AsQueryable();
            if (query.Name != null)
                items = items.Where(item => item.Name == query.Name.Trim());
            if (query.From != null)
                items = items.Where(item => item.Date >= query.From.Value.UtcDateTime);
            if (query.To != null)
                items = items.Where(item => item.Date < query.To.Value.UtcDateTime);

            return await items
                .Include(e => e.Documents)
                .AsNoTracking()
                .OrderBy(e => e.Date)
                .ThenBy(e => e.Id)
                .Skip(query.Offset)
                .Take(query.Limit)
                .ToListAsync(cancellationToken);
        }

        public Event? GetById(Guid id)
        {
            return _context.Events
                .Include(e => e.Documents)
                .FirstOrDefault(e => e.Id == id);
        }

        public async Task<Event?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            using var operation = await _context.EnterOperationAsync(cancellationToken);

            return await _context.Events
                .Include(e => e.Documents)
                .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
        }

        public void Update(Event eventEntity)
        {
            ArgumentNullException.ThrowIfNull(eventEntity);

            _context.Events.Update(eventEntity);
            _context.SaveChanges();
        }

        public async Task UpdateAsync(Event eventEntity, CancellationToken cancellationToken = default)
        {
            using var operation = await _context.EnterOperationAsync(cancellationToken);

            ArgumentNullException.ThrowIfNull(eventEntity);

            await _context.SaveChangesAsync(cancellationToken);
        }

        public void Remove(Guid id)
        {
            var eventEntity = GetById(id);
            if (eventEntity == null)
                throw new KeyNotFoundException();

            _context.Events.Remove(eventEntity);
            _context.SaveChanges();
        }

        public async Task RemoveAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var eventEntity = await GetByIdAsync(id, cancellationToken);
            using var operation = await _context.EnterOperationAsync(cancellationToken);
            if (eventEntity == null)
                throw new KeyNotFoundException();

            _context.Events.Remove(eventEntity);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
