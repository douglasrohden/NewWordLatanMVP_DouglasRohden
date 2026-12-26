namespace Horizonte.Api.Domain;

// Values are in Spanish because they are stored and shown exactly like this.
public enum UserRole { Usuario, Admin }

public enum CategoryType { Ingreso, Pago }

public enum Recurrence { Unica, Semanal, Quincenal, Mensual }

public enum Priority { Esencial, NoEsencial }

public enum InstallmentStatus { Pendiente, Pagada }
