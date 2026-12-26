using Markirator.Core.UseCases.Common;
using Markirator.Core.UseCases.Complex.FindRestoreMatches;

namespace Markirator.Core.UseCases.Complex.GetRestoreScopes;

internal interface IGetRestoreScopes_UseCase : IUseCase<EmptyParams, RestoreScope[]>;
