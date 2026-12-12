namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Base de todo comando, com ou sem dados de retorno. Os comportamentos que só fazem sentido para quem
/// altera estado (como a transação) exigem este tipo, então uma consulta nunca os recebe.
/// </summary>
public interface IBaseCommand;
