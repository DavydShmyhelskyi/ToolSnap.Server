namespace Application.Common.Exceptions;

/// <summary>
/// Відмова за правилами модуля з готовим текстом для людини. Синхронізація показує
/// його телефону як є, контролери повертають 400 (або 404 для <see cref="RecordNotFoundException"/>).
/// </summary>
public class RuleViolationException(string message) : Exception(message);

/// <summary>Запису немає або він належить іншій компанії.</summary>
public class RecordNotFoundException(string message) : RuleViolationException(message);
