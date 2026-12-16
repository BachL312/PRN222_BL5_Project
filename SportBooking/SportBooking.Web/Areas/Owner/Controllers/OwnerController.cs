using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SportBooking.Areas.Owner.Controllers;

[Area("Owner"), Authorize(Roles = "Owner")]
public abstract class OwnerController : SportBooking.Controllers.AppController;
