using Iceshrimp.Backend.Core.Middleware;
using static Iceshrimp.Frontend.Plugin.Pages.Shared.RootComponent;

namespace Iceshrimp.Frontend.Plugin.Components.Helpers;

[Authenticate("role:admin")]
[RequireAuthorization]
public class AdminComponentBase : AsyncComponentBase;