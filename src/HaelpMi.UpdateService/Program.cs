using HaelpMi.UpdateService;

// Dieser Einstieg nennt bewusst keinen Typ aus Core oder einem Host-Framework: Der Dienst muss sich beim Dienststeuerungs-Manager
// melden, bevor irgendetwas Schweres geladen wird (siehe ServiceEntry).
return ServiceEntry.Run(args);
