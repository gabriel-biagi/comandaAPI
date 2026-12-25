using comandaAPI.Infrastructure.Data.Context;
using comandaAPI.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace comandaAPI.Infrastructure.Repositories;

public class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly ComandaDbContext _context;

    public RefreshTokenRepository(ComandaDbContext context)
    {
        _context = context;
    }

    public async Task<RefreshTokenEntity?> GetByHashedTokenAsync(string hashedToken)
    {
        return await _context.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.HashedToken == hashedToken && rt.ExpiresAt > DateTime.UtcNow);
    }

    public async Task AddAsync(RefreshTokenEntity entity)
    {
        await _context.RefreshTokens.AddAsync(entity);
    }

    public async Task RemoveAsync(RefreshTokenEntity entity)
    {
        _context.RefreshTokens.Remove(entity);
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }

    // Runs immediately, without SaveChangesAsync, and joins the current transaction if there is one.
    public async Task RemoveAllByUserIdAsync(string userId)
    {
        await _context.RefreshTokens
            .Where(rt => rt.UserId == userId)
            .ExecuteDeleteAsync();
    }
}