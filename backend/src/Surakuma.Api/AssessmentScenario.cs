using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Surakuma.Domain;
using Surakuma.Infrastructure;
using VolunteerTaskStatus = Surakuma.Domain.TaskStatus;

internal static class AssessmentScenario
{
    private sealed record Region(string Code, string City, string Division, string Crisis, string Drill, string Currency, double Lat, double Lng);
    private static readonly Region[] Regions =
    [
        new("LK", "Colombo", "Colombo", "Kelani River flood response", "Hill country landslide response", "LKR", 6.93, 79.89),
        new("IN", "Chennai", "Chennai", "Adyar River flood response", "Coastal cyclone recovery", "INR", 13.08, 80.27),
        new("NP", "Kathmandu", "Kathmandu", "Bagmati River flood response", "Kathmandu Valley earthquake recovery", "NPR", 27.71, 85.32)
    ];

    private static string OrganisationName(string country, bool partner = false) => partner
        ? $"Surakuma community relief partner ({country}, exercise)" : $"Surakuma emergency response ({country}, exercise)";

    internal static async Task SeedAsync(CrisisDbContext db, UserManager<AppUser> users, AssessmentAccount[] accounts)
    {
        foreach (var region in Regions)
        {
            var division = await db.Set<AdministrativeDivision>().Where(d => d.CountryCode == region.Code && d.Name == region.Division)
                .OrderBy(d => d.LevelName).Select(d => (Guid?)d.Id).FirstOrDefaultAsync();
            var org = new Organisation { Name = OrganisationName(region.Code) };
            var partner = new Organisation { Name = OrganisationName(region.Code, true) };
            db.AddRange(org, partner);
            foreach (var organisation in new[] { org, partner })
                db.Add(new OrganisationCountry { OrganisationId = organisation.Id, CountryCode = region.Code, VerificationState = "LegacyActive" });
            var depot = new Depot { OrganisationId = org.Id, CountryCode = region.Code, Name = region.City + " relief depot (exercise)", Location = region.City };
            var active = new Crisis { Name = region.Crisis + " (exercise)", District = region.Division, CountryCode = region.Code,
                AdministrativeDivisionId = division, Latitude = region.Lat, Longitude = region.Lng, PrimaryOrganisationId = org.Id,
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-105) };
            var historical = new Crisis { Name = region.Drill + " (exercise)", District = region.Division, CountryCode = region.Code,
                AdministrativeDivisionId = division, Latitude = region.Lat, Longitude = region.Lng, PrimaryOrganisationId = org.Id,
                Type = region.Code == "LK" ? "Landslide" : region.Code == "IN" ? "Cyclone" : "Earthquake", Active = false, CreatedAt = DateTimeOffset.UtcNow.AddMonths(-4) };
            db.AddRange(depot, active, historical);
            await db.SaveChangesAsync();

            var identities = new Dictionary<string, List<(AppUser User, VolunteerProfile? Volunteer)>>();
            foreach (var account in accounts.Where(a => a.CountryCode == region.Code))
            {
                var identity = await AddAccountAsync(db, users, account, org, partner, depot, active, historical);
                if (!identities.TryGetValue(account.Role, out var roleUsers))
                    identities[account.Role] = roleUsers = [];
                roleUsers.Add(identity);
            }
            SeedOperations(db, region, active, historical, org, partner, depot, identities);
            await db.SaveChangesAsync();
        }
    }

    internal static async Task AddRealAccountsAsync(CrisisDbContext db, UserManager<AppUser> users, AssessmentAccount[] accounts)
    {
        foreach (var account in accounts)
        {
            if (await users.FindByEmailAsync(account.Email) is not null)
                continue;
            var region = Regions.Single(r => r.Code == account.CountryCode);
            var org = await db.Set<Organisation>().SingleAsync(o => o.Name == OrganisationName(region.Code));
            var partner = await db.Set<Organisation>().SingleAsync(o => o.Name == OrganisationName(region.Code, true));
            var depot = await db.Set<Depot>().SingleAsync(d => d.OrganisationId == org.Id && d.CountryCode == region.Code);
            var active = await db.Set<Crisis>().SingleAsync(c => c.PrimaryOrganisationId == org.Id && c.Name == region.Crisis + " (exercise)");
            var historical = await db.Set<Crisis>().SingleAsync(c => c.PrimaryOrganisationId == org.Id && c.Name == region.Drill + " (exercise)");
            var (user, _) = await AddAccountAsync(db, users, account, org, partner, depot, active, historical);
            if (account.Role == Roles.Citizen)
                AddRequest(db, region, active, org, user.Id, null, "welcome", AidCategory.FoodWater, RequestStatus.Submitted, 3,
                    "Three food packs requested after the exercise flood.", DateTimeOffset.UtcNow);
        }
    }

    private static async Task<(AppUser User, VolunteerProfile? Volunteer)> AddAccountAsync(CrisisDbContext db, UserManager<AppUser> users,
        AssessmentAccount account, Organisation org, Organisation partner, Depot depot, Crisis active, Crisis historical)
    {
        var user = new AppUser { Email = account.Email, UserName = account.Email, DisplayName = account.DisplayName,
            EmailConfirmed = true, LockoutEnabled = true, IsSystemAdministrator = account.Role == Roles.Administrator };
        if (!(await users.CreateAsync(user, account.Password)).Succeeded || !(await users.AddToRoleAsync(user, account.Role)).Succeeded)
            throw new InvalidOperationException($"Could not provision an assessment account for {account.Role} in {account.CountryCode}. Check the configured account and password policy.");

        Guid organisationId = account.Role == Roles.Partner || account.PartnerOrganisation ? partner.Id : org.Id;
        VolunteerProfile? volunteer = null;
        switch (account.Role)
        {
            case Roles.Administrator:
                break;
            case Roles.Citizen:
                db.Add(new Household { UserId = user.Id, Size = 4 });
                break;
            case Roles.Donor:
                db.Add(new DonorProfile { UserId = user.Id, DisplayName = user.DisplayName });
                break;
            default:
                db.Add(new Membership { UserId = user.Id, Role = account.Role, CountryCode = account.CountryCode,
                    OrganisationId = account.Role == Roles.CountryAdministrator ? null : organisationId,
                    AvailableForAssignment = account.Role == Roles.CaseManager,
                    DepotId = account.Role == Roles.Logistics && organisationId == org.Id ? depot.Id : null });
                if (account.Role == Roles.Coordinator && organisationId == org.Id)
                {
                    db.Add(new CrisisAssignment { UserId = user.Id, CrisisId = active.Id });
                    db.Add(new CrisisAssignment { UserId = user.Id, CrisisId = historical.Id });
                }
                if (account.Role == Roles.Volunteer)
                {
                    volunteer = new VolunteerProfile { UserId = user.Id, CountryCode = account.CountryCode, OrganisationId = organisationId,
                        Skills = "distribution, first aid", Availability = "Exercise shifts", Verified = true,
                        ServiceLatitude = active.Latitude, ServiceLongitude = active.Longitude, ServiceLocationConsent = true,
                        ServiceRegionId = active.AdministrativeDivisionId };
                    db.Add(volunteer);
                    db.Add(new VolunteerAvailabilityWindow { UserId = user.Id, StartsAt = DateTimeOffset.UtcNow.AddHours(-1), EndsAt = DateTimeOffset.UtcNow.AddDays(28) });
                }
                break;
        }
        return (user, volunteer);
    }

    private static void SeedOperations(CrisisDbContext db, Region region, Crisis active, Crisis historical, Organisation org, Organisation partner,
        Depot depot, Dictionary<string, List<(AppUser User, VolunteerProfile? Volunteer)>> identities)
    {
        string Actor(string role) => identities[role][0].User.Id;
        var now = DateTimeOffset.UtcNow;
        var citizen = Actor(Roles.Citizen);
        var manager = Actor(Roles.CaseManager);
        var logistics = Actor(Roles.Logistics);
        var coordinator = Actor(Roles.Coordinator);
        var submitted = AddRequest(db, region, active, org, citizen, manager, "medical", AidCategory.Medical, RequestStatus.Submitted, 2,
            "Two first-aid kits are requested at the exercise collection point.", now);
        AddRequest(db, region, active, org, citizen, manager, "under-review", AidCategory.FoodWater, RequestStatus.UnderReview, 5,
            "A household with interrupted supplies needs five food packs. A case manager is checking the details.", now.AddHours(-8));
        var approved = AddRequest(db, region, active, org, citizen, manager, "food", AidCategory.FoodWater, RequestStatus.Approved, 10,
            "A household needs ten food packs after the exercise flood.", now.AddDays(-1));
        var placement = AddRequest(db, region, active, org, citizen, manager, "shelter", AidCategory.Shelter, RequestStatus.InProgress, 1,
            "Four people need step-free temporary accommodation during the exercise.", now.AddDays(-2));
        placement.HouseholdSize = 4;
        placement.AccessibilityNeeds = "Step-free access";
        var completed = AddRequest(db, region, historical, org, citizen, manager, "delivered", AidCategory.FoodWater, RequestStatus.Closed, 4,
            "Household food packs delivered during the earlier exercise.", now.AddDays(-90));
        completed.DeliveredQuantity = completed.Quantity;
        // A weekly archive supports the existing forecasting and reporting queries.
        for (int week = 1; week <= 14; week++)
        {
            var prior = AddRequest(db, region, active, org, citizen, manager, $"week-{week}", AidCategory.FoodWater, RequestStatus.Closed,
                2 + week % 3, "Completed household food support in an earlier exercise.", now.AddDays(-7 * week));
            prior.DeliveredQuantity = prior.Quantity;
        }

        var food = new Resource { OrganisationId = org.Id, CountryCode = region.Code, DepotId = depot.Id, Name = "Family food packs",
            Unit = "packs", Category = AidCategory.FoodWater, Stock = 80, Reserved = 3, LocationText = depot.Location,
            Latitude = region.Lat, Longitude = region.Lng, Suitability = "Sealed family food packs" };
        db.AddRange(food, new Resource { OrganisationId = org.Id, CountryCode = region.Code, DepotId = depot.Id, Name = "First-aid kits", Unit = "kits",
            Category = AidCategory.Medical, Stock = 18, LocationText = depot.Location, Latitude = region.Lat, Longitude = region.Lng },
            new Resource { OrganisationId = partner.Id, CountryCode = region.Code, Name = "Partner family food packs", Unit = "packs", Category = AidCategory.FoodWater,
                Stock = 24, LocationText = region.City, Latitude = region.Lat, Longitude = region.Lng });
        var pendingNeed = new CaseNeed { RequestId = approved.Id, Name = food.Name, Category = AidCategory.FoodWater, Unit = food.Unit,
            RequiredQuantity = 10, ApprovedQuantity = 10 };
        var fulfilledNeed = new CaseNeed { RequestId = completed.Id, Name = food.Name, Category = AidCategory.FoodWater, Unit = food.Unit,
            RequiredQuantity = 4, ApprovedQuantity = 4, DeliveredQuantity = 4 };
        db.AddRange(pendingNeed, fulfilledNeed);
        var delivered = new ResourceAllocation { RequestId = completed.Id, ResourceId = food.Id, NeedId = fulfilledNeed.Id, Quantity = 4,
            RequestQuantity = 4, CitizenReceivedQuantity = 4, Status = AllocationStatus.Delivered, ApprovedBy = coordinator,
            PackedBy = logistics, PackedAt = completed.CreatedAt, CreatedAt = completed.CreatedAt };
        var receipt = new DeliveryConfirmation { AllocationId = delivered.Id, ConfirmedQuantity = 4, ReceivedAt = completed.CreatedAt,
            ReceivedBy = "Exercise household", ActorId = logistics, Method = "Direct", Note = "Exercise delivery verified" };
        db.AddRange(delivered, receipt,
            new ResourceAllocation { RequestId = approved.Id, ResourceId = food.Id, NeedId = pendingNeed.Id, Quantity = 3,
                RequestQuantity = 3, Status = AllocationStatus.Reserved, ApprovedBy = coordinator },
            new StockMovement { ResourceId = food.Id, CrisisId = historical.Id, RequestId = completed.Id, CreatedAt = completed.CreatedAt,
                Quantity = -4, Kind = "Dispatch", ActorId = logistics, Note = "Historical exercise dispatch" });

        var shelter = new Shelter { OrganisationId = org.Id, CountryCode = region.Code, AdministrativeDivisionId = active.AdministrativeDivisionId,
            Name = region.City + " community hall (exercise)", Address = region.City, Latitude = region.Lat, Longitude = region.Lng,
            Capacity = 80, Reserved = 4, Accessible = true, Facilities = "Step-free entrance, water, toilets and family spaces", OperationalUpdatedAt = now };
        db.AddRange(shelter, new ShelterAllocation { ShelterId = shelter.Id, RequestId = placement.Id, People = 4, Status = StayStatus.Reserved,
            ApprovedBy = Actor(Roles.ShelterAdmin) });

        var volunteer = identities[Roles.Volunteer][0];
        var shift = new VolunteerTask { RequestId = completed.Id, VolunteerId = volunteer.Volunteer!.Id, Title = "Confirm distribution counts",
            RequiredSkill = "distribution", Status = VolunteerTaskStatus.Completed, DueAt = completed.CreatedAt.AddDays(1), CreatedAt = completed.CreatedAt };
        db.AddRange(shift, new VolunteerTaskEvent { TaskId = shift.Id, ActorId = volunteer.User.Id, Action = "Submitted",
            WorkDescription = "Confirmed four packs were handed over", Outcome = "Completed", PeopleAssisted = 4, CreatedAt = shift.CreatedAt },
            new VolunteerTaskEvent { TaskId = shift.Id, ActorId = Actor(Roles.VolunteerCoordinator), Action = "Verified", CreatedAt = shift.CreatedAt });

        var campaign = new FundingCampaign { OrganisationId = org.Id, CountryCode = region.Code, CrisisId = active.Id,
            Name = region.City + " flood relief (exercise)", Purpose = "Food assistance and temporary shelter", Currency = region.Currency, Budget = 100000 };
        var donor = db.ChangeTracker.Entries<DonorProfile>().Single(e => e.Entity.UserId == Actor(Roles.Donor)).Entity;
        var donation = new Donation { CampaignId = campaign.Id, DonorId = donor.Id, Kind = DonationKind.Monetary, Category = AidCategory.FoodWater,
            Unit = region.Currency, Amount = 7500, State = DonationState.Allocated, ReceiptReference = $"DEMO-{region.Code}-001" };
        var allocation = new DonationAllocation { DonationId = donation.Id, RequestId = approved.Id, Amount = 5000 };
        var archivedCampaign = new FundingCampaign { OrganisationId = org.Id, CountryCode = region.Code, CrisisId = historical.Id, Open = false,
            Name = region.City + " completed relief exercise", Purpose = "Historical household food distribution", Currency = region.Currency, Budget = 25000 };
        var archivedDonation = new Donation { CampaignId = archivedCampaign.Id, DonorId = donor.Id, Kind = DonationKind.Monetary,
            Category = AidCategory.FoodWater, Unit = region.Currency, Amount = 2400, State = DonationState.Distributed, ReceiptReference = $"DEMO-{region.Code}-002" };
        var archivedAllocation = new DonationAllocation { DonationId = archivedDonation.Id, RequestId = completed.Id, Amount = 2400 };
        db.AddRange(campaign, donation, allocation, archivedCampaign, archivedDonation, archivedAllocation,
            new DonationExpenditure { AllocationId = archivedAllocation.Id, DeliveryConfirmationId = receipt.Id, Amount = 2400, Reference = "Exercise fulfilment receipt" });

        db.AddRange(new PublicAlert { CrisisId = active.Id, Title = "Flood response exercise in " + region.City,
            Message = "Exercise notice for the Surakuma assessment. No public action is required.", Authority = "Surakuma assessment team",
            Area = region.City, ExpiresAt = now.AddDays(30), Published = true, PublishedAt = now },
            new Recommendation { RequestId = submitted.Id, Category = submitted.Category, Priority = Priority.High,
                Provider = "Deterministic fallback", Model = "assessment exercise fixture", Fallback = true,
                Explanation = "Example recommendation from the exercise. Staff can run a fresh assessment and review the supporting evidence." },
            new Notification { UserId = citizen, RequestId = approved.Id, EventId = Guid.NewGuid(), Message = "Your exercise food request was approved." },
            new AuditEvent { CountryCode = region.Code, ActorId = coordinator, Action = "AssessmentSampleDelivery", EntityType = "AssistanceRequest",
                EntityId = completed.Id, Detail = "Historical exercise assistance completed", CreatedAt = completed.CreatedAt });
    }

    private static AssistanceRequest AddRequest(CrisisDbContext db, Region region, Crisis crisis, Organisation org, string citizen,
        string? caseManager, string scenario, AidCategory category, RequestStatus status, decimal quantity, string description, DateTimeOffset createdAt)
    {
        var request = new AssistanceRequest { CitizenId = citizen, CrisisId = crisis.Id, OrganisationId = org.Id, Category = category,
            Priority = category == AidCategory.Medical ? Priority.High : Priority.Normal, Quantity = quantity,
            Unit = category switch { AidCategory.FoodWater => "packs", AidCategory.Medical => "kits", _ => "household" },
            Description = description, LocationText = region.City + " collection point (exercise)", AdministrativeDivisionId = crisis.AdministrativeDivisionId,
            Latitude = region.Lat, Longitude = region.Lng, Status = status, CreatedAt = createdAt, UpdatedAt = createdAt,
            AssignedCaseManagerId = caseManager, AssignmentStatus = caseManager is null ? AssignmentStatus.Unassigned : AssignmentStatus.AutoAssigned,
            HouseholdSize = 3, Synthetic = true, SubmissionKey = "assessment-" + region.Code + "-" + scenario };
        db.AddRange(request, new RequestHistory { RequestId = request.Id, ActorId = caseManager ?? citizen,
            Status = status.ToString(), Note = "Assessment exercise record", CreatedAt = createdAt });
        return request;
    }
}
