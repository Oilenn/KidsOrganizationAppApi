using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System;
using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Repository.Interface;
using Microsoft.EntityFrameworkCore;

namespace KidsOrganizationApp.Repository
{
    public class ChildRepository : IChildRepository
    {
        private readonly AppDbContext _context;

        public ChildRepository(AppDbContext appDbContext)
        {
            _context = appDbContext;
        }

        public async Task<List<Child>> GetPageAsync(PersonQuery query, CancellationToken cancellationToken)
        {
            var items = _context.Children.AsQueryable();
            if (query.Name != null)
                items = items.Where(item => item.FullName.Name == query.Name.Trim());
            if (query.Surname != null)
                items = items.Where(item => item.FullName.Surname == query.Surname.Trim());
            if (query.Patronymic != null)
                items = items.Where(item => item.FullName.Patronymic == query.Patronymic.Trim());
            if (query.MembershipStatus != null)
                items = items.Where(item => item.MembershipStatus == query.MembershipStatus);

            return await items
                .AsNoTracking()
                .Include(person => person.Parents)
                .Include(person => person.Documents)
                .OrderBy(person => person.FullName.Surname)
                .ThenBy(person => person.FullName.Name)
                .ThenBy(person => person.Id)
                .Skip(query.Offset)
                .Take(query.Limit)
                .AsSplitQuery()
                .ToListAsync(cancellationToken);
        }

        public void Add(Child child)
        {
            _context.Children.Add(child);
            _context.SaveChanges();
        }

        public async Task AddAsync(Child child, CancellationToken cancellationToken = default)
        {
            using var operation = await _context.EnterOperationAsync(cancellationToken);

            _context.Children.Add(child);
            await _context.SaveChangesAsync(cancellationToken);
        }

        public List<Child> GetAll()
        {
            return _context.Children
                .AsSplitQuery()
                .Include(child => child.Parents)
                .Include(child => child.Documents)
                .ToList();
        }

        public async Task<List<Child>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            using var operation = await _context.EnterOperationAsync(cancellationToken);

            return await _context.Children
                .AsSplitQuery()
                .Include(child => child.Parents)
                .Include(child => child.Documents)
                .ToListAsync(cancellationToken);
        }

        public Child? GetById(Guid id)
        {
            return _context.Children
                .AsSplitQuery()
                .Include(child => child.Parents)
                .Include(child => child.Documents)
                .FirstOrDefault(child => child.Id == id);
        }

        public async Task<Child?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            using var operation = await _context.EnterOperationAsync(cancellationToken);

            return await _context.Children
                .AsSplitQuery()
                .Include(child => child.Parents)
                .Include(child => child.Documents)
                .FirstOrDefaultAsync(child => child.Id == id, cancellationToken);
        }

        public List<Child> GetByName(string name)
        {
            return _context.Children
                .Include(c => c.Documents)
                .AsSplitQuery()
                .Include(c => c.Parents)
                .Where(c => c.FullName.Name == name)
                .ToList();
        }

        public async Task<List<Child>> GetByNameAsync(string name, CancellationToken cancellationToken = default)
        {
            using var operation = await _context.EnterOperationAsync(cancellationToken);

            return await _context.Children
                .Include(c => c.Documents)
                .AsSplitQuery()
                .Include(c => c.Parents)
                .Where(c => c.FullName.Name == name)
                .ToListAsync(cancellationToken);
        }

        public List<Child> GetBySurname(string surname)
        {
            return _context.Children
                .Include(c => c.Documents)
                .AsSplitQuery()
                .Include(c => c.Parents)
                .Where(c => c.FullName.Surname == surname)
                .ToList();
        }

        public async Task<List<Child>> GetBySurnameAsync(string surname, CancellationToken cancellationToken = default)
        {
            using var operation = await _context.EnterOperationAsync(cancellationToken);

            return await _context.Children
                .Include(c => c.Documents)
                .AsSplitQuery()
                .Include(c => c.Parents)
                .Where(c => c.FullName.Surname == surname)
                .ToListAsync(cancellationToken);
        }

        public List<Child> GetByPatronymic(string patronymic)
        {
            return _context.Children
                .Include(c => c.Documents)
                .AsSplitQuery()
                .Include(c => c.Parents)
                .Where(c => c.FullName.Patronymic == patronymic)
                .ToList();
        }

        public async Task<List<Child>> GetByPatronymicAsync(string patronymic, CancellationToken cancellationToken = default)
        {
            using var operation = await _context.EnterOperationAsync(cancellationToken);

            return await _context.Children
                .Include(c => c.Documents)
                .AsSplitQuery()
                .Include(c => c.Parents)
                .Where(c => c.FullName.Patronymic == patronymic)
                .ToListAsync(cancellationToken);
        }

        public void Remove(Guid id)
        {
            var child = GetById(id);
            if (child == null)
                throw new KeyNotFoundException();

            _context.Remove(child);
            _context.SaveChanges();
        }

        public async Task RemoveAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var child = await GetByIdAsync(id, cancellationToken);
            using var operation = await _context.EnterOperationAsync(cancellationToken);
            if (child == null)
                throw new KeyNotFoundException();

            _context.Remove(child);
            await _context.SaveChangesAsync(cancellationToken);
        }

        public void Update(Child child)
        {
            ArgumentNullException.ThrowIfNull(child);

            _context.Children.Update(child);
            _context.SaveChanges();
        }

        public async Task UpdateAsync(Child child, CancellationToken cancellationToken = default)
        {
            using var operation = await _context.EnterOperationAsync(cancellationToken);

            ArgumentNullException.ThrowIfNull(child);

            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
