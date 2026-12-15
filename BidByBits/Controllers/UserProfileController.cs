using BidByBits.Data;
using BidByBits.Data.Models;
using BidByBits.Data.Resources;
using BidByBits.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace BidByBits.Controllers;

public class UserProfileController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public UserProfileController(ApplicationDbContext db, IStringLocalizer<SharedResource> localizer)
    {
        _db = db;
        _localizer = localizer;
    }

    // GET: /profile/me
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var userId = int.Parse(userIdStr);

        var user = await _db.Users.FindAsync(userId);
        if (user is null) return NotFound();

        // Get stats
        var totalListings = await _db.Items.CountAsync(i => i.OwnerId == userId && i.Status != ItemStatus.Cancelled);
        var totalSold = await _db.Items.CountAsync(i => i.OwnerId == userId && i.Status == ItemStatus.Sold);
        var totalRatings = await _db.Ratings.CountAsync(r => r.ToUserId == userId);
        var avgScore = user.AverageScore;

        return View(new ProfileViewModel
        {
            Id = user.Id,
            DisplayName = user.DisplayName,
            Email = user.Email,
            Role = user.Role.ToString(),
            AverageScore = avgScore,
            TotalRatings = totalRatings,
            TotalListings = totalListings,
            TotalSold = totalSold,
            CreatedAt = user.CreatedAt
        });
    }

    // GET: /profile/edit
    [Authorize]
    public async Task<IActionResult> Edit()
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var userId = int.Parse(userIdStr);

        var user = await _db.Users.FindAsync(userId);
        if (user is null) return NotFound();

        return View(new EditProfileViewModel
        {
            DisplayName = user.DisplayName,
            Email = user.Email,
            ShippingName = user.ShippingName,
            ShippingPhone = user.ShippingPhone,
            ShippingCity = user.ShippingCity,
            ShippingAddress = user.ShippingAddress
        });
    }

    // POST: /profile/update
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(EditProfileViewModel model)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var userId = int.Parse(userIdStr);

        var user = await _db.Users.FindAsync(userId);
        if (user is null) return NotFound();

        model.DisplayName = model.DisplayName?.Trim() ?? string.Empty;
        model.Email = model.Email?.Trim() ?? string.Empty;

        // Manual validation below is the single source of truth for these two
        // fields: drop any binder-produced entries first so framework-default
        // (non-localized) messages can never shadow the localized ones.
        ModelState.Remove(nameof(model.DisplayName));
        ModelState.Remove(nameof(model.Email));

        // Validate before writing anything, with localized messages.
        if (model.DisplayName.Length < 2 || model.DisplayName.Length > 100)
            ModelState.AddModelError(nameof(model.DisplayName), _localizer["ProfileEdit_DisplayNameRequired"].Value);

        if (model.Email.Length == 0)
            ModelState.AddModelError(nameof(model.Email), _localizer["ProfileEdit_EmailRequired"].Value);
        else if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(model.Email))
            ModelState.AddModelError(nameof(model.Email), _localizer["Err_InvalidEmailFormat"].Value);
        else
        {
            // Registration lowercases emails and the unique index is
            // case-sensitive, so normalize here too and reject duplicates
            // instead of letting SaveChanges throw.
            var newEmail = model.Email.ToLowerInvariant();
            var emailTaken = await _db.Users.AnyAsync(u => u.Id != userId && u.Email.ToLower() == newEmail);
            if (emailTaken)
                ModelState.AddModelError(nameof(model.Email), _localizer["Err_EmailRegistered"].Value);
        }

        if (!ModelState.IsValid)
            return View("Edit", model);

        user.DisplayName = model.DisplayName;
        user.Email = model.Email.ToLowerInvariant();
        user.ShippingName = model.ShippingName?.Trim();
        user.ShippingPhone = model.ShippingPhone?.Trim();
        user.ShippingCity = model.ShippingCity?.Trim();
        user.ShippingAddress = model.ShippingAddress?.Trim();
        await _db.SaveChangesAsync();

        TempData["Success"] = _localizer["Msg_ProfileUpdated"].Value;
        return RedirectToAction("Me");
    }

    // GET: /profile/{id} - view another user's public profile
    public async Task<IActionResult> View(int id)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Id == id && u.IsActive);

        if (user is null) return NotFound();

        // Load recent ratings with rater names (separate query: SQLite can't
        // translate Include(...).ThenInclude(...) over a filtered collection)
        var ratings = await _db.Ratings
            .Where(r => r.ToUserId == id)
            .Include(r => r.FromUser)
            .OrderByDescending(r => r.CreatedAt)
            .Take(10)
            .ToListAsync();

        // Get stats
        var totalListings = await _db.Items.CountAsync(i => i.OwnerId == id && i.Status != ItemStatus.Cancelled);
        var totalSold = await _db.Items.CountAsync(i => i.OwnerId == id && i.Status == ItemStatus.Sold);
        var totalRatings = await _db.Ratings.CountAsync(r => r.ToUserId == id);

        var viewModel = new PublicProfileViewModel
        {
            Id = user.Id,
            DisplayName = user.DisplayName,
            AverageScore = user.AverageScore,
            TotalRatings = totalRatings,
            TotalListings = totalListings,
            TotalSold = totalSold,
            MemberSince = user.CreatedAt,
            Ratings = ratings.Select(r => new RatingSummaryDto
            {
                Score = r.Score,
                Comment = r.Comment,
                FromUser = r.FromUser?.DisplayName ?? "Unknown",
                CreatedAt = r.CreatedAt
            }).ToList()
        };

        // Can rate if current user is logged in and not the profile owner
        var currentUserIdStr = HttpContext.Session.GetString("UserId");
        if (!string.IsNullOrEmpty(currentUserIdStr) && int.Parse(currentUserIdStr) != id)
        {
            viewModel.CanRate = true;
        }

        ViewBag.Profile = viewModel;
        return View();
    }

    // POST: /profile/rate/{userId}
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Rate(int userId, int score, string? comment)
    {
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (string.IsNullOrEmpty(userIdStr)) return RedirectToAction("Login", "Auth");
        var currentUserId = int.Parse(userIdStr);

        if (userId == currentUserId) return BadRequest(_localizer["Msg_CannotRateSelf"].Value);
        if (score < 1 || score > 5) return BadRequest(_localizer["Msg_InvalidScoreRange"].Value);

        // Check for duplicate rating
        var existing = await _db.Ratings
            .FirstOrDefaultAsync(r => r.FromUserId == currentUserId && r.ToUserId == userId);

        if (existing != null)
        {
            existing.Score = score;
            existing.Comment = comment?.Trim();
        }
        else
        {
            _db.Ratings.Add(new Rating
            {
                FromUserId = currentUserId,
                ToUserId = userId,
                Score = score,
                Comment = comment?.Trim()
            });
        }

        // Save the rating first so the recalculation below sees it
        await _db.SaveChangesAsync();

        // Recalculate average score for the rated user (now includes the saved rating)
        var allRatings = await _db.Ratings.Where(r => r.ToUserId == userId).ToListAsync();
        var user = await _db.Users.FindAsync(userId);
        if (user != null && allRatings.Count > 0)
        {
            user.AverageScore = Math.Round((decimal)allRatings.Average(r => r.Score), 2);
            await _db.SaveChangesAsync();
        }

        TempData["Success"] = _localizer["Msg_RatingSubmitted"].Value;
        return RedirectToAction("View", new { id = userId });
    }
}