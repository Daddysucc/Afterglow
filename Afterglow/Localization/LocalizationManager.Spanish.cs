using System.Collections.Generic;

namespace Afterglow.Localization;

public partial class LocalizationManager
{
    private static readonly IReadOnlyDictionary<string, string> SpanishLocalization =
        new Dictionary<string, string>
        {
            [nameof(SunsetLabel)] = "Puesta",
            [nameof(SunriseLabel)] = "Amanecer",
            [nameof(OffsetTooltipHeader)] =
                "Los valores actuales de temperatura y brillo están ajustados por un desplazamiento:",
            [nameof(TemperatureOffsetLabel)] = "Desplazamiento de temperatura:",
            [nameof(BrightnessOffsetLabel)] = "Desplazamiento de brillo:",
            [nameof(ClickToResetLabel)] = "Clic para restablecer",
            [nameof(OffsetLabel)] = "desplazamiento",
            [nameof(ToggleAfterglowTooltip)] = "Activar/desactivar Afterglow",
            [nameof(HideToTrayTooltip)] = "Minimizar Afterglow en la bandeja del sistema",
            [nameof(PreviewText)] = "VISTA PREVIA",
            [nameof(StopPreviewTooltip)] = "Detener vista previa",
            [nameof(StartPreviewTooltip)] = "Vista previa del ciclo de 24 horas",
            [nameof(OpenSettingsTooltip)] = "Abrir ajustes",
            [nameof(ResetTooltip)] =
                "Restablecer los ajustes de esta pestaña a sus valores predeterminados (las demás pestañas conservan los suyos)",
            [nameof(ResetTabSettingsButton)] = "Restablecer ajustes de «{0}»",
            [nameof(LanguageLabel)] = "Idioma",
            [nameof(LanguageTooltip)] = "Idioma de interfaz preferido",
            [nameof(WallpaperSeparateMonitorsTooltip)] =
                "Dibuja un cielo distinto en cada pantalla, cada uno con su propio horizonte",
            [nameof(DynamicWallpaperStopTooltip)] =
                "Dejar de recorrer el día y volver al cielo en directo",
            [nameof(HueAllLightsFilterTooltip)] =
                "Mostrar todas las luces de las habitaciones elegidas",
            [nameof(HueAttentionFilterTooltip)] = "Mostrar solo las luces que requieren atención",
            [nameof(ThemeLabel)] = "Tema",
            [nameof(ThemeTooltip)] =
                "Ventanas oscuras o claras, igual que Windows, o claras de día y oscuras tras la puesta de sol",
            [nameof(ThemeSystemOption)] = "Igual que Windows",
            [nameof(ThemeLightOption)] = "Claro",
            [nameof(ThemeDarkOption)] = "Oscuro",
            [nameof(ThemeSunOption)] = "Según el sol",
            [nameof(StartWithWindowsLabel)] = "Iniciar con Windows",
            [nameof(StartWithWindowsTooltip)] = "Iniciar Afterglow al arrancar Windows",
            [nameof(DefaultToDayConfigLabel)] = "Colores de día al estar apagado o en pausa",
            [nameof(DefaultToDayConfigTooltip)] =
                "Cuando Afterglow está desactivado o en pausa, usar la temperatura y el brillo de día en lugar de los colores normales de la pantalla",
            [nameof(PauseWhenFullscreenLabel)] = "Pausar en pantalla completa",
            [nameof(PauseWhenFullscreenTooltip)] =
                "Pausar Afterglow cuando alguna ventana a pantalla completa esté en primer plano",
            [nameof(GammaSmoothingLabel)] = "Transición suave",
            [nameof(GammaSmoothingTooltip)] =
                "Hacer una transición suave al activar o desactivar Afterglow, para que tus ojos se adapten",
            [nameof(GammaPollingLabel)] = "Mantener los colores",
            [nameof(GammaPollingTooltip)] =
                "Volver a aplicar los colores con regularidad, por si otro programa o un juego los restablece",
            [nameof(DayTemperatureTooltip)] = "Temperatura de color durante el día",
            [nameof(NightTemperatureTooltip)] = "Temperatura de color durante la noche",
            [nameof(DayBrightnessTooltip)] = """
                Brillo durante el día

                Este ajuste de brillo se aplica al gamma de colores, no al brillo real del monitor.
                Si su ordenador ya puede ajustar automáticamente el brillo de la pantalla según las condiciones de iluminación (común en portátiles), se recomienda deshabilitar el control de brillo de Afterglow manteniendo ambos ajustes de brillo al 100%.
                """,
            [nameof(NightBrightnessTooltip)] = """
                Brillo durante la noche

                Este ajuste de brillo se aplica al gamma de colores, no al brillo real del monitor.
                Si su ordenador ya puede ajustar automáticamente el brillo de la pantalla según las condiciones de iluminación (común en portátiles), se recomienda deshabilitar el control de brillo de Afterglow manteniendo ambos ajustes de brillo al 100%.
                """,
            [nameof(TransitionDurationTooltip)] =
                "Duración del tiempo que tarda en cambiar entre las configuraciones diurna y nocturna",
            [nameof(TransitionOffsetTooltip)] =
                "Desplazamiento que especifica cuán temprano o tarde comienza la transición, relativo al amanecer y al atardecer",
            [nameof(ManualLabel)] = "Manual",
            [nameof(ManualTooltip)] = "Configurar el amanecer y el atardecer manualmente",
            [nameof(LocationBasedLabel)] = "Basado en ubicación",
            [nameof(LocationBasedTooltip)] =
                "Configurar tu ubicación para calcular automáticamente las horas de amanecer y atardecer",
            [nameof(YourLocationLabel)] = "Tu ubicación:",
            [nameof(AutoDetectLocationTooltip)] =
                "Intentar detectar la ubicación automáticamente según tu dirección IP",
            [nameof(LocationQueryTooltip)] = """
                Especifica tu ubicación con coordenadas geográficas o una consulta de búsqueda

                Ejemplos de entradas válidas:
                **41.25, -120.9762**
                **41.25°N, 120.9762°W**
                **New York, USA**
                **Germany**
                """,
            [nameof(SetLocationTooltip)] = "Establecer ubicación",
            [nameof(LocationErrorText)] = "Error al resolver la ubicación, inténtalo de nuevo",
            [nameof(ToggleAfterglowHotkeyLabel)] = "Alternar Afterglow",
            [nameof(ToggleAfterglowHotkeyTooltip)] =
                "Atajo global para activar/desactivar Afterglow",
            [nameof(ToggleWindowLabel)] = "Alternar ventana",
            [nameof(ToggleWindowHotkeyTooltip)] =
                "Atajo global para mostrar/ocultar la ventana principal de Afterglow",
            [nameof(IncreaseTemperatureOffsetLabel)] = "Desplazamiento de temperatura ↑",
            [nameof(IncreaseTemperatureOffsetTooltip)] =
                "Atajo global para aumentar el desplazamiento de temperatura actual",
            [nameof(DecreaseTemperatureOffsetLabel)] = "Desplazamiento de temperatura ↓",
            [nameof(DecreaseTemperatureOffsetTooltip)] =
                "Atajo global para disminuir el desplazamiento de temperatura actual",
            [nameof(IncreaseBrightnessOffsetLabel)] = "Desplazamiento de brillo ↑",
            [nameof(IncreaseBrightnessOffsetTooltip)] =
                "Atajo global para aumentar el desplazamiento de brillo actual",
            [nameof(DecreaseBrightnessOffsetLabel)] = "Desplazamiento de brillo ↓",
            [nameof(DecreaseBrightnessOffsetTooltip)] =
                "Atajo global para disminuir el desplazamiento de brillo actual",
            [nameof(ResetOffsetLabel)] = "Restablecer desplazamiento",
            [nameof(ResetOffsetHotkeyTooltip)] =
                "Atajo global para restablecer los desplazamientos de temperatura y brillo actuales",
            [nameof(AppWhitelistLabel)] = "Lista blanca de aplicaciones",
            [nameof(RefreshAppsTooltip)] = "Actualizar aplicaciones en ejecución",
            [nameof(PauseForWhitelistedTooltip)] =
                "Pausar Afterglow cuando una de las aplicaciones o títulos de ventana seleccionados esté en primer plano",
            [nameof(TraySettingsMenuItem)] = "Ajustes",
            [nameof(TrayDisableUntilSunriseMenuItem)] = "Amanecer",
            [nameof(TrayExitMenuItem)] = "Salir",
            [nameof(TrayTooltipDisabled)] = "Desactivado",
            [nameof(CloseButton)] = "Cerrar",
            [nameof(UnstableBuildTitle)] = "Advertencia de compilación inestable",
            [nameof(UnstableBuildMessage)] = """
                Estás usando una compilación de desarrollo de {0}. Estas compilaciones no han sido probadas exhaustivamente y pueden contener errores.

                Si quieres cambiar a una versión estable, puedes descargarla desde la página de versiones.
                """,
            [nameof(SeeReleasesButton)] = "Ver versiones",
            [nameof(LimitedGammaRangeTitle)] = "Rango gamma limitado",
            [nameof(LimitedGammaRangeMessage)] = """
                {0} ha detectado que los controles de rango gamma extendido no están habilitados en este sistema.
                Esto puede hacer que algunas configuraciones de color no funcionen correctamente.

                Presiona CORREGIR para desbloquear el rango gamma. Pueden requerirse privilegios de administrador.
                """,
            [nameof(FixButton)] = "Corregir",
            [nameof(WelcomeTitle)] = "¡Bienvenido!",
            [nameof(WelcomeMessage)] = """
                ¡Gracias por instalar {0}!
                Para una experiencia más personalizada, establece tu configuración solar preferida.

                Presiona OK para abrir los ajustes.
                """,
            [nameof(OkButton)] = "OK",
            [nameof(AlreadyRunningTitle)] = "Ya se está ejecutando",
            [nameof(AlreadyRunningMessage)] =
                "Otra copia de {0}, o el {1} original, ya se está ejecutando. Ciérrala desde su icono en la bandeja del sistema y vuelve a iniciar {0}.",
            [nameof(TemporaryLocationNote)] =
                "{0} se está ejecutando desde una carpeta temporal (como Descargas), así que no se iniciará con Windows desde ahí. Para conservarlo, usa el instalador, o mueve {1} a una carpeta permanente y ejecútalo desde allí.",
            // Dashboard
            [nameof(BedtimeLabel)] = "Hora de dormir",
            [nameof(DayStateLabel)] = "Día",
            [nameof(EveningStateLabel)] = "Tarde",
            [nameof(NightStateLabel)] = "Noche",
            [nameof(SunriseTransitionPhaseLabel)] = "Transición del amanecer",
            [nameof(SunsetTransitionPhaseLabel)] = "Transición del atardecer",
            [nameof(NightTransitionPhaseLabel)] = "Transición a la noche",
            [nameof(StatusDayScheduleText)] = "Horario de día activo a {0} K y {1} % de brillo.",
            [nameof(StatusEveningScheduleText)] =
                "Horario de tarde activo a {0} K y {1} % de brillo.",
            [nameof(StatusNightScheduleText)] =
                "Horario nocturno activo a {0} K y {1} % de brillo.",
            [nameof(StatusWarmingText)] = "Calentando a {0} K {2}.",
            [nameof(StatusCoolingText)] = "Enfriando a {0} K {2}.",
            [nameof(StatusDimmingText)] = "Bajando el brillo a {1} % {2}.",
            [nameof(StatusBrighteningText)] = "Subiendo el brillo a {1} % {2}.",
            [nameof(StatusWarmingDimmingText)] =
                "Calentando a {0} K y bajando el brillo a {1} % {2}.",
            [nameof(StatusWarmingBrighteningText)] =
                "Calentando a {0} K y subiendo el brillo a {1} % {2}.",
            [nameof(StatusCoolingDimmingText)] =
                "Enfriando a {0} K y bajando el brillo a {1} % {2}.",
            [nameof(StatusCoolingBrighteningText)] =
                "Enfriando a {0} K y subiendo el brillo a {1} % {2}.",
            [nameof(StatusForDayText)] = "para el día",
            [nameof(StatusForEveningText)] = "para la tarde",
            [nameof(StatusForNightText)] = "para la noche",
            [nameof(StatusManualOverrideText)] = "Ajuste manual activo a {0} K y {1} % de brillo.",
            [nameof(StatusPausedRemoteStreamingText)] =
                "En pausa por transmisión remota, con el color nativo restaurado.",
            [nameof(StatusPausedFullScreenText)] =
                "En pausa mientras una aplicación está en pantalla completa.",
            [nameof(StatusPausedScreenLockedText)] =
                "En pausa mientras la pantalla está bloqueada.",
            [nameof(StatusPausedManuallyText)] =
                "En pausa manual, con el horario automático suspendido.",
            [nameof(StatusPausedAutomaticallyText)] =
                "En pausa automática, con el color nativo restaurado.",
            [nameof(StatusPausedRemoteStreamingDayText)] =
                "En pausa por transmisión, con la configuración diurna restaurada.",
            [nameof(StatusPausedAutomaticallyDayText)] =
                "En pausa automática, con la configuración diurna restaurada.",
            [nameof(StatusGrayscaleText)] = "Escala de grises activa a {0} K y {1} % de brillo.",
            [nameof(StatusGrayscaleNeutralText)] =
                "Escala de grises activa con punto blanco neutro.",
            [nameof(StatusGrayscaleSnoozedText)] = "Escala de grises desactivada durante {0}.",
            [nameof(StatusGrayscaleHeldText)] =
                "Escala de grises desactivada hasta el próximo cambio de horario.",
            [nameof(StatusPreviewText)] = "Vista previa de las próximas 24 horas…",
            [nameof(PausedRemoteStreamingLabel)] = "En pausa (transmisión remota)",
            [nameof(PausedScreenLockedLabel)] = "En pausa (pantalla bloqueada)",
            [nameof(PausedFullScreenLabel)] = "En pausa (aplicación en pantalla completa)",
            [nameof(PausedWhitelistLabel)] = "En pausa (aplicación de la lista blanca)",
            [nameof(StatusPausedGameText)] = "En pausa mientras juegas a {0}.",
            [nameof(StatusPausedGameDayText)] =
                "En pausa por {0}, con colores diurnos restaurados.",
            [nameof(PausedGameLabel)] = "En pausa (juego)",
            [nameof(PausedCaption)] = "{0} · {1} K (brillo {2})",
            [nameof(SolarEventPastText)] = "{0}: hace {1}",
            [nameof(SolarEventFutureText)] = "{0}: en {1}",
            [nameof(SolarEventNowText)] = "{0}: ahora",
            [nameof(DurationMinuteText)] = "1 minuto",
            [nameof(DurationMinutesText)] = "{0} minutos",
            [nameof(DurationHourText)] = "1 hora",
            [nameof(DurationHoursText)] = "{0} horas",
            [nameof(ActivePhaseCaption)] = "Fase activa: {0} · {1} K (brillo {2})",
            [nameof(ActiveStageTemperatureTooltip)] =
                "Arrastra para ajustar la temperatura de color de la etapa actual ({0})",
            [nameof(ManualScheduleText)] = "Horario manual",
            [nameof(LocationNotSetText)] = "Ubicación: sin definir",
            [nameof(LocationCoordinatesText)] = "Ubicación: {0}",
            [nameof(OpenLocationSettingsTooltip)] = "Cambiar los ajustes de ubicación",
            // Cycle
            [nameof(EveningStageTooltip)] =
                "Usar una configuración intermedia de tarde desde la puesta de sol hasta el inicio de la noche, en lugar de cambiar directamente a la configuración nocturna al ponerse el sol",
            [nameof(EveningTemperatureTooltip)] =
                "Temperatura de color entre la puesta de sol y el inicio de la noche",
            [nameof(EveningBrightnessTooltip)] = """
                Brillo entre la puesta de sol y el inicio de la noche

                Ten en cuenta que este ajuste de brillo se aplica a la gamma de color, no al brillo real del monitor.
                """,
            [nameof(NightStartTimeTooltip)] = """
                Hora en la que comienza la transición de la configuración de tarde a la nocturna (ajustada por el desplazamiento de transición, igual que la puesta de sol)

                Si la noche empieza antes de que termine la transición de la puesta de sol, la etapa de tarde se omite ese día.
                """,
            // Settings page
            [nameof(BackTooltip)] = "Volver al panel (los cambios se guardan)",
            [nameof(ProjectPageTooltip)] = "Afterglow en GitHub",
            [nameof(CycleTabName)] = "Ciclo y colores",
            [nameof(ScheduleTabName)] = "Horario y ubicación",
            [nameof(RulesTabName)] = "Pausas",
            [nameof(ControlsTabName)] = "Aplicación y controles",
            [nameof(DayCardSubtitle)] = "Del amanecer a la puesta de sol",
            [nameof(EveningCardSubtitle)] = "De la puesta de sol a la hora de dormir",
            [nameof(NightCardSubtitle)] = "De {0} al amanecer",
            [nameof(TemperatureLabel)] = "Temperatura",
            [nameof(BrightnessLabel)] = "Brillo",
            [nameof(BedtimeNightStartLabel)] = "Hora de dormir (inicio de la noche)",
            [nameof(TransitionsCardTitle)] = "Transiciones",
            [nameof(DurationLabel)] = "Duración",
            [nameof(TransitionOffsetShortLabel)] = "Desplazamiento",
            [nameof(LocationCardTitle)] = "Ubicación y coordenadas",
            [nameof(LocationCardSubtitle)] =
                "Se usa para calcular el amanecer y la puesta de sol. Busca un lugar, introduce coordenadas o detéctalo automáticamente.",
            [nameof(LocationInUseText)] = "Usando {0}, {1}",
            [nameof(SolarScheduleCardTitle)] = "Horario solar",
            [nameof(SolarScheduleCardSubtitle)] =
                "Calcula el amanecer y la puesta de sol a partir de tu ubicación, o establécelos manualmente.",
            [nameof(OffLabel)] = "Desactivado",
            // Rules & whitelist
            [nameof(AutoPauseCardTitle)] = "Pausa automática inteligente",
            [nameof(AutoPauseCardSubtitle)] =
                "Restablecer temporalmente los colores normales en estas situaciones.",
            [nameof(PauseWhenScreenLockedLabel)] = "Pausar cuando la pantalla esté bloqueada",
            [nameof(PauseWhenScreenLockedTooltip)] =
                "Pausar Afterglow mientras el equipo esté bloqueado",
            [nameof(WhitelistCardSubtitle)] =
                "Pausar Afterglow mientras un programa seleccionado o una ventana coincidente esté en primer plano.",
            [nameof(UpdateAvailableButton)] = "Actualización disponible",
            [nameof(UpdateAvailableTooltip)] = "{0} {1} está disponible. Haz clic para actualizar.",
            [nameof(UpdateAvailableTitle)] = "{0} {1} está disponible",
            [nameof(UpdateNotificationText)] = "Haz clic para ver las novedades y actualizar.",
            [nameof(UpdateNoNotesText)] = "Esta versión no indica qué ha cambiado.",
            [nameof(UpdateChangesHeading)] = "Novedades de la {0}",
            [nameof(UpdateNowButton)] = "Actualizar",
            [nameof(LaterButton)] = "Más tarde",
            [nameof(UpdateDownloadingText)] = "Descargando actualización… {0}",
            [nameof(UpdateInstallingText)] = "Instalando actualización…",
            [nameof(UpdateFailedButton)] = "Actualizar manualmente",
            [nameof(UpdateFailedTooltip)] =
                "{0} no pudo actualizarse. Haz clic para abrir la página de descarga.",
            [nameof(CheckForUpdatesLabel)] = "Buscar actualizaciones",
            [nameof(CheckForUpdatesTooltip)] =
                "Buscar de vez en cuando una versión más reciente en GitHub. No se descarga nada automáticamente.",
            [nameof(CheckForUpdatesNowTooltip)] = "Buscar actualizaciones ahora",
            [nameof(CheckNowButton)] = "Comprobar ahora",
            [nameof(UpdateCheckNeverOption)] = "Nunca",
            [nameof(UpdateCheckDailyOption)] = "Cada día",
            [nameof(UpdateCheckWeeklyOption)] = "Cada semana",
            [nameof(UpdateCheckEveryTwoWeeksOption)] = "Cada dos semanas",
            [nameof(CurrentVersionText)] = "Versión {0}",
            [nameof(LastUpdateCheckText)] = "Última comprobación: {0}",
            [nameof(HueCardTitle)] = "Philips Hue",
            [nameof(HueCardSubtitle)] =
                "Haz que las luces Hue sigan el ciclo de color mientras este PC está encendido y se vean tan cálidas como la pantalla.",
            [nameof(HueEnabledLabel)] = "Controlar las luces Hue",
            [nameof(HueEnabledTooltip)] =
                "Las luces encendidas de las habitaciones elegidas siguen el ciclo de color. Nunca se encienden solas, y vuelven a como estaban cuando Afterglow se detiene (también cuando el PC se apaga o entra en suspensión). Una luz que cambies tú se deja como está hasta que se apague y se vuelva a encender.",
            [nameof(HueBridgeLabel)] = "Dirección del puente",
            [nameof(HueBridgeTooltip)] =
                "La dirección IP de tu puente Hue (aparece en la app Hue, en Ajustes, Puentes). Déjala vacía para encontrar el puente automáticamente.",
            [nameof(HueBridgePlaceholder)] = "Buscar automáticamente",
            [nameof(HueConnectButton)] = "Conectar",
            [nameof(HueReconnectButton)] = "Volver a conectar",
            [nameof(HueDisconnectButton)] = "Desconectar",
            [nameof(HueDisconnectTooltip)] =
                "Devolver las luces a como estaban y olvidar este puente (para volver a conectarse hay que pulsar de nuevo su botón)",
            [nameof(HueForgetBridgeButton)] = "Olvidar puente",
            [nameof(HueForgetBridgeTooltip)] =
                "Desconectar y olvidar también la dirección del puente y las habitaciones y luces elegidas, para empezar de nuevo",
            [nameof(HueCancelButton)] = "Cancelar",
            [nameof(HueConnectTooltip)] =
                "Conectar con el puente: después de hacer clic, pulsa el botón de la parte superior del puente antes de 30 segundos",
            [nameof(HueRoomsLabel)] = "Habitaciones",
            [nameof(HueFollowTemperatureLabel)] = "Seguir la temperatura",
            [nameof(HueFollowTemperatureTooltip)] =
                "Las luces adoptan la temperatura de color del ciclo (hasta donde pueden, de unos 2000 K a 6500 K)",
            [nameof(LightWarmthLabel)] = "Calidez",
            [nameof(LightWarmthTooltip)] =
                "Cuánto más cálidas que la pantalla se ajustan las luces, para que parezcan tan cálidas como ella. Las luces que muestran colores pasan a ámbar y naranja cuando se quedan sin blancos cálidos.",
            [nameof(HueFollowBrightnessLabel)] = "Seguir el brillo",
            [nameof(HueFollowBrightnessTooltip)] =
                "Las luces adoptan el brillo del ciclo (el 100 % de Afterglow es el brillo máximo)",
            [nameof(HuePauseWithScreenLabel)] = "Pausar con la pantalla",
            [nameof(HuePauseWithScreenTooltip)] =
                "Las luces también vuelven a su estado anterior mientras la pantalla está en pausa automáticamente (aplicaciones a pantalla completa, aplicaciones de la lista blanca, transmisión remota, pantalla bloqueada)",
            [nameof(LightDimmingLabel)] = "Atenuación",
            [nameof(LightDimmingTooltip)] =
                "Cuánto se atenúan las luces cuando la pantalla se atenúa. Con ×2.0 equilibran una atenuación acogedora por la noche con el brillo completo de día (una pantalla atenuada y cálida emite mucha menos luz de lo que sugiere su brillo); los valores más bajos las mantienen más brillantes y los más altos las atenúan más. El brillo máximo de una pantalla sin tinte siempre se mantiene.",
            [nameof(DynamicWallpaperCardTitle)] = "Fondo de pantalla dinámico",
            [nameof(DynamicWallpaperCardSubtitle)] =
                "Un cielo espectral en vivo detrás de los iconos del escritorio que sigue al sol y el tiempo casi sin consumo.",
            [nameof(DynamicWallpaperEnabledLabel)] = "Dibujar el fondo de pantalla",
            [nameof(DynamicWallpaperEnabledTooltip)] =
                "Muestra un cielo físico fluido detrás de los iconos del escritorio manteniendo intacto tu fondo debajo y siguiendo automáticamente al sol, la luna y el tiempo local (0 % de uso de GPU en reposo).",
            [nameof(WallpaperSpanMonitorsLabel)] =
                "Extender un único cielo por todos los monitores",
            [nameof(WallpaperSpanMonitorsTooltip)] =
                "Dibuja un único cielo continuo sobre todo el escritorio multimonitor —alineado desde el borde superior del monitor más alto hasta el inferior del más bajo— en lugar de repetir un horizonte distinto en cada pantalla. No consume recursos adicionales cuando está desactivado.",
            [nameof(LockScreenMatchedLabel)] = "Mostrarlo también en la pantalla de bloqueo",
            [nameof(LockScreenMatchedTooltip)] =
                "Pone en la pantalla de bloqueo el cielo de la pantalla principal, con el tiempo incluido. Sigue al cielo cada 10 minutos más o menos, y al bloquear la pantalla. Tu propia imagen de la pantalla de bloqueo vuelve cuando se desactiva (Contenido destacado de Windows o una presentación vuelve como su imagen actual: vuelve a activarlo en Configuración › Personalización › Pantalla de bloqueo).",
            [nameof(AccentColorMatchedLabel)] = "Ajustar el color de énfasis",
            [nameof(AccentColorMatchedTooltip)] =
                "Ajusta el color de énfasis de Windows al del cielo: azul cobalto de día, ámbar cálido al amanecer, atardecer y tarde, e índigo profundo de noche. Solo cambia cuando no se ve o tras apartarte del PC para evitar tirones. Tu propio color de énfasis vuelve cuando se desactiva.",
            [nameof(SkyWeatherLocationMissingHint)] =
                "Establece tu ubicación en la pestaña «Horario y ubicación» para mostrar el tiempo.",
            // What the dynamic wallpaper shows, on the dashboard
            [nameof(WallpaperWaitingText)] = "Esperando el tiempo",
            [nameof(SkyKindClear)] = "Cielo despejado",
            [nameof(SkyKindHighClouds)] = "Nubes altas",
            [nameof(SkyKindPartlyCloudy)] = "Algo nublado",
            [nameof(SkyKindMostlyCloudy)] = "Muy nublado",
            [nameof(SkyKindOvercast)] = "Cubierto",
            [nameof(SkyKindFog)] = "Niebla",
            [nameof(SkyKindHaze)] = "Calima",
            [nameof(SkyKindDust)] = "Polvo",
            [nameof(SkyKindLightRain)] = "Lluvia ligera",
            [nameof(SkyKindRain)] = "Lluvia",
            [nameof(SkyKindHeavyRain)] = "Lluvia intensa",
            [nameof(SkyKindSnow)] = "Nieve",
            [nameof(SkyKindHeavySnow)] = "Nieve intensa",
            [nameof(SkyKindThunderstorm)] = "Tormenta",
            [nameof(DynamicWallpaperStepButton)] = "Siguiente hora del día",
            [nameof(DynamicWallpaperStepTooltip)] =
                "Para probarlo: avanza 90 minutos cada vez y ajusta la pantalla, las luces, el fondo de pantalla y el color de énfasis a esa hora del día",
            [nameof(DynamicWallpaperStopButton)] = "Detener",
            [nameof(DynamicWallpaperPreviewingText)] = "Vista previa de {0}",
            [nameof(HueNotConnectedText)] =
                "Haz clic en Conectar y pulsa el botón de tu puente Hue.",
            [nameof(HueSearchingText)] = "Buscando tu puente Hue…",
            [nameof(HueNoBridgeFoundText)] =
                "No se encontró ningún puente Hue. Escribe su dirección IP y haz clic en Conectar.",
            [nameof(HueWaitingForButtonText)] =
                "Pulsa el botón de la parte superior de tu puente Hue…",
            [nameof(HueButtonNotPressedText)] =
                "No se pulsó el botón del puente a tiempo. Haz clic en Conectar para volver a intentarlo.",
            [nameof(HueConnectedText)] = "Conectado al puente Hue.",
            [nameof(HueNoRoomsText)] =
                "Conectado. Elige las habitaciones cuyas luces siguen a Afterglow.",
            [nameof(HuePausedText)] =
                "Conectado. Las luces volverán a seguir a Afterglow en cuanto se vuelva a activar.",
            [nameof(HuePausedWithScreenText)] =
                "Conectado. Las luces están en pausa junto con la pantalla y volverán a seguir a Afterglow cuando se reanude.",
            [nameof(HueFollowingText)] = "Luces que siguen a Afterglow: {0}",
            [nameof(HueFollowingUnresponsiveText)] =
                "Luces que siguen a Afterglow: {0} ({1} no responden; se vuelve a intentar de vez en cuando)",
            [nameof(HueShowLightsTooltip)] =
                "Mostrar u ocultar las luces de las habitaciones elegidas, para elegir cuáles siguen a Afterglow",
            [nameof(HueUnnamedLightText)] = "Luz sin nombre",
            [nameof(HueLightFollowingText)] = "Siguiendo",
            [nameof(HueLightNotRespondingText)] =
                "No responde; se vuelve a intentar de vez en cuando",
            [nameof(HueLightLeftAloneText)] =
                "Cambiada en otro lugar; se deja así hasta que se apague y se vuelva a encender",
            [nameof(HueLightOffText)] = "Apagada",
            [nameof(HueLightExcludedText)] = "Excluida",
            [nameof(HueLightWaitingText)] = "Aún no sigue",
            [nameof(HueFollowAgainButton)] = "Volver a seguir",
            [nameof(HueFollowAgainTooltip)] = "Hacer que esta luz vuelva a seguir a Afterglow",
            [nameof(HuePausedUntilText)] =
                "Las luces están en pausa hasta las {0} y vuelven a como estaban mientras tanto.",
            [nameof(HuePausedUntilResumedText)] =
                "Las luces están en pausa hasta que se reanuden desde la bandeja, y vuelven a como estaban mientras tanto.",
            [nameof(TrayPauseLightsMenuItem)] = "Pausar luces",
            [nameof(TrayResumeLightsMenuItem)] = "Reanudar luces",
            [nameof(TrayTurnOnLightsMenuItem)] = "Encender luces ({0})",
            [nameof(HueLightNotAdjustableText)] = "No se puede ajustar (solo encender y apagar)",
            [nameof(HueLightNothingFollowedText)] =
                "Nada que seguir (solo puede hacer lo que no se sigue)",
            [nameof(HueLightPausedText)] = "En pausa",
            [nameof(HueFollowingNoneText)] =
                "Ninguna luz está siguiendo ahora mismo. Las luces de las habitaciones elegidas siguen a Afterglow en cuanto se encienden.",
            [nameof(HueShutdownLabel)] = "Al apagar o suspender el PC",
            [nameof(HueShutdownTooltip)] =
                "Qué pasa con las luces que siguen a Afterglow cuando este PC se apaga, se reinicia, cierra la sesión o se suspende. Las luces que encendió Afterglow se apagan (salvo con un ajuste personalizado), y las que cambiaste tú se dejan como están.",
            [nameof(HueShutdownLeaveOption)] = "Dejar las luces como están",
            [nameof(HueShutdownRestoreOption)] = "Devolver las luces a como estaban",
            [nameof(HueShutdownTurnOffOption)] = "Apagar las luces",
            [nameof(HuePauseActionLabel)] = "Cuando las luces están en pausa",
            [nameof(HuePauseActionTooltip)] =
                "Qué hacen las luces que siguen a Afterglow mientras están en pausa: desde la bandeja o con un atajo, mientras Afterglow está en pausa, o junto con la pantalla. Las luces apagadas para una pausa se vuelven a encender después.",
            [nameof(HueCustomOption)] = "Personalizado",
            [nameof(HueLookTemperatureLabel)] = "Temperatura",
            [nameof(HueLookTemperatureTooltip)] =
                "La temperatura de color de las propias luces (las luces de color llegan un poco más cálidas que las blancas). Mantén pulsado el botón del ratón sobre el control para verla en las luces; vuelven en cuanto lo sueltas.",
            [nameof(HueLookBrightnessLabel)] = "Brillo",
            [nameof(HueLookBrightnessTooltip)] =
                "Qué tan brillantes son las luces. Mantén pulsado el botón del ratón sobre el control para verlo en las luces; vuelven en cuanto lo sueltas.",
            [nameof(HueTurnOnAtStartLabel)] = "Encender las luces al iniciar Afterglow",
            [nameof(HueTurnOnAtStartTooltip)] =
                "Enciende todas las luces de las habitaciones elegidas (excepto las excluidas) al iniciar Afterglow, como al encender el PC o iniciar sesión, y al despertar de la suspensión",
            [nameof(HueReclaimLabel)] = "Cuando las luces se cambian en otro lugar",
            [nameof(HueReclaimTooltip)] =
                "Cuando una luz se cambia fuera de Afterglow (en la app Hue, con un interruptor, una escena o un asistente de voz), se deja como está; este es el tiempo, contado desde su último cambio. «Volver a seguir» en la lista de luces la sigue de nuevo al instante.",
            [nameof(HueReclaimNeverOption)] = "Dejarlas así hasta apagarlas y encenderlas",
            [nameof(HueLightLeftAloneUntilText)] =
                "Cambiada en otro lugar; se sigue de nuevo a las {0}",
            [nameof(SmartLightsTabName)] = "Fondo y luces",
            [nameof(HueReclaimAfterOption)] = "Volver a seguir tras un tiempo fijado",
            [nameof(HueReclaimAfterLabel)] = "Tras",
            [nameof(MinutesValueText)] = "{0} min",
            [nameof(HoursValueText)] = "{0} h",
            [nameof(HoursMinutesValueText)] = "{0} h {1} min",
            [nameof(HueFollowingCardTitle)] = "Seguimiento",
            [nameof(HueFollowingCardSubtitle)] =
                "Qué toman las luces de la pantalla, y cuánto más cálidas y tenues son a su lado.",
            [nameof(HueReclaimCardTitle)] = "Cambios en otro lugar",
            [nameof(HueReclaimCardSubtitle)] =
                "Las luces cambiadas en la app Hue, con un interruptor, una escena o un asistente de voz se dejan como están un rato.",
            [nameof(HuePausingCardTitle)] = "Pausa",
            [nameof(HuePausingCardSubtitle)] = "Qué hacen las luces mientras están en pausa.",
            [nameof(HueStartupCardTitle)] = "Inicio y apagado",
            [nameof(HueStartupCardSubtitle)] =
                "Qué hacen las luces al iniciar Afterglow, y cuando el PC se apaga o se suspende.",
            [nameof(HueUnreachableText)] =
                "No se pudo conectar con el puente Hue. Se volverá a intentar en breve.",
            [nameof(HueUnauthorizedText)] =
                "El puente Hue ya no acepta Afterglow. Haz clic en Volver a conectar y pulsa el botón del puente.",
            [nameof(HueCertificateChangedText)] =
                "En esta dirección ha respondido algo distinto de tu puente Hue. Si has cambiado de puente, haz clic en Volver a conectar.",
            [nameof(NeverCheckedText)] = "Aún no se ha comprobado",
            [nameof(UpdateCheckingText)] = "Buscando actualizaciones…",
            [nameof(UpToDateText)] = "{0} {1} es la versión más reciente.",
            [nameof(UpdateCheckFailedText)] =
                "No se pudieron buscar actualizaciones. Comprueba tu conexión a Internet e inténtalo de nuevo.",
            [nameof(UpdateCheckUnavailableText)] =
                "Las versiones de desarrollo no buscan actualizaciones.",
            [nameof(WhitelistedApplicationsPauseLabel)] =
                "Pausar con aplicaciones de la lista blanca",
            [nameof(WhitelistedApplicationsPauseTooltip)] =
                "Pausar mientras la ventana en primer plano pertenezca a una de las aplicaciones seleccionadas",
            [nameof(WhitelistedWindowTitlesPauseLabel)] =
                "Pausar con títulos de ventana de la lista blanca",
            [nameof(WhitelistedWindowTitlesPauseTooltip)] =
                "Pausar mientras el título de la ventana en primer plano contenga una de las palabras clave (sin distinguir mayúsculas)",
            [nameof(WindowTitleKeywordPlaceholder)] = "Palabra clave del título, p. ej. Netflix",
            [nameof(AddButton)] = "AÑADIR",
            [nameof(RemoveWindowTitleTooltip)] = "Quitar palabra clave",
            [nameof(PerMonitorWhitelistPauseLabel)] =
                "Pausar solo el monitor con la ventana coincidente",
            [nameof(PerMonitorWhitelistPauseTooltip)] =
                "Los demás monitores siguen ajustados, y el monitor de la ventana coincidente sigue en pausa mientras usas otra aplicación. Si está desactivado, se pausan todos mientras una ventana coincidente esté en primer plano.",
            [nameof(PerMonitorFullscreenPauseLabel)] =
                "Pausar solo el monitor en pantalla completa",
            [nameof(PerMonitorFullscreenPauseTooltip)] =
                "Cuando una aplicación en pantalla completa esté en primer plano, restablecer los colores normales solo en la pantalla que la muestra y mantener las demás pantallas en el ciclo",
            [nameof(PauseWhenGamingLabel)] = "Pausar mientras juegas",
            [nameof(PauseWhenGamingTooltip)] =
                "Restaurar los colores normales mientras un juego esté en primer plano, tanto a pantalla completa como en ventana. Los juegos se reconocen gracias a Game Bar y a las bibliotecas de Steam, Epic, EA, Ubisoft, GOG, Riot y Xbox.",
            [nameof(PerMonitorGamePauseLabel)] = "Pausar solo el monitor que muestra el juego",
            [nameof(PerMonitorGamePauseTooltip)] =
                "Los demás monitores siguen ajustados, y el monitor del juego sigue en pausa mientras usas otra aplicación. Si está desactivado, se pausan todos mientras un juego esté en primer plano.",
            [nameof(RecentGamesLabel)] = "Detecciones recientes",
            [nameof(RecentGamesEmptyText)] =
                "Aún no se ha detectado ningún juego. Los juegos a los que juegues aparecerán aquí.",
            [nameof(NotAGameButton)] = "No es un juego",
            [nameof(NotAGameTooltip)] = "Dejar de pausar para esta aplicación",
            [nameof(NonGamesLabel)] = "No son juegos",
            [nameof(RemoveNonGameTooltip)] = "Volver a tratar como juego",
            [nameof(GameReasonKnownText)] = "Conocido por {0}",
            [nameof(GameReasonFolderText)] = "Carpeta de {0}",
            [nameof(GameReasonLauncherText)] = "Iniciado por {0}",
            [nameof(GamePathHiddenText)] = "Ruta oculta por el juego",
            [nameof(StreamingAutoPauseLabel)] =
                "Pausar durante la transmisión remota (Sunshine / RDP)",
            [nameof(StreamingAutoPauseTooltip)] =
                "Restablecer los colores normales en todas las pantallas mientras este equipo se transmite con Sunshine o se usa mediante Escritorio remoto",
            [nameof(StreamingPortsLabel)] = "Puertos TCP de transmisión",
            [nameof(StreamingPortsTooltip)] =
                "Escritorio remoto se detecta automáticamente, en cualquier puerto. Sunshine y otras aplicaciones de transmisión se detectan por una conexión activa en uno de estos puertos TCP locales, separados por comas (p. ej., 48010 para Sunshine, o 48010, 27036 para incluir también Steam Remote Play).",
            [nameof(DisplaysCardTitle)] = "Pantallas conectadas",
            [nameof(DisplaysCardSubtitle)] =
                "Excluye pantallas o ajusta su calidez de forma individual. Las pantallas se reconocen de nuevo al volver a conectarlas.",
            [nameof(IdentifyButton)] = "IDENTIFICAR",
            [nameof(IdentifyTooltip)] = "Mostrar el número de cada pantalla en ella",
            [nameof(OffsetScalingLabel)] = "Escalado del desplazamiento",
            [nameof(OffsetScalingTooltip)] =
                "Cómo se aplica el desplazamiento de temperatura de cada pantalla a medida que el ciclo pasa del día a la noche",
            [nameof(PerceptualOffsetScalingOption)] = "Perceptual",
            [nameof(FixedOffsetScalingOption)] = "Fija",
            [nameof(PerceptualOffsetScalingDescription)] =
                "Los desplazamientos de temperatura son exactos a tu temperatura de día y se escalan de forma perceptual hacia la tarde y la noche, para que distintos tipos de pantalla sigan visualmente igualados.",
            [nameof(FixedOffsetScalingDescription)] =
                "Los desplazamientos de temperatura se aplican siempre como el mismo número fijo de kelvin, sin escalado entre el día y la noche.",
            [nameof(NoDisplaysText)] = "No se detectaron pantallas.",
            [nameof(PrimaryBadge)] = "PRINCIPAL",
            [nameof(DisplayEnabledTooltip)] =
                "Aplicar Afterglow a esta pantalla. Una pantalla excluida se mantiene con colores neutros.",
            [nameof(MonitorTemperatureOffsetLabel)] = "Desplazamiento de temperatura",
            [nameof(MonitorTemperatureOffsetTooltip)] =
                "Desplaza la temperatura de color solo en esta pantalla. Con el escalado perceptual, es el desplazamiento a tu temperatura de día.",
            [nameof(MonitorBrightnessOffsetLabel)] = "Desplazamiento de brillo",
            [nameof(MonitorBrightnessOffsetTooltip)] =
                "Se suma al brillo actual solo en esta pantalla",
            [nameof(ResetOffsetsTooltip)] = "Restablecer desplazamientos",
            [nameof(ReferenceDisplayNote)] =
                "Pantalla de referencia · Sigue el horario principal de «Ciclo y colores»",
            [nameof(EffectiveNowText)] = "Ahora: {0} K · {1}",
            [nameof(ExcludedNeutralText)] = "Excluida · Neutra 6600 K",
            [nameof(DisconnectedDisplaysLabel)] = "Pantallas desconectadas guardadas ({0})",
            [nameof(ForgetButton)] = "Olvidar",
            [nameof(ForgetDisplayTooltip)] = "Eliminar las preferencias guardadas de esta pantalla",
            // Controls & app
            [nameof(HotkeysCardTitle)] = "Atajos globales",
            [nameof(HotkeysCardSubtitle)] =
                "Haz clic en un campo y pulsa una combinación de teclas para asignarla.",
            [nameof(AppCardTitle)] = "Aplicación",
            [nameof(AdvancedCardTitle)] = "Avanzado",
            [nameof(BedtimeSummaryTooltip)] =
                "La hora de dormir se ajusta junto con los colores de la tarde, en la pestaña Ciclo y colores.",
            [nameof(StartMinimizedLabel)] = "Iniciar minimizado",
            [nameof(StartMinimizedTooltip)] =
                "Ocultar Afterglow en la bandeja del sistema al iniciarse, incluso cuando se abre manualmente",
            [nameof(ExtendedGammaRangeLabel)] = "Permitir colores más cálidos y tenues",
            [nameof(ExtendedGammaRangeTooltip)] =
                "Permite que Windows vaya más cálido y tenue que su límite habitual. Cambiarlo requiere permisos de administrador.",
            [nameof(GammaPollingIntervalLabel)] = "Volver a aplicar cada",
            [nameof(GammaPollingIntervalTooltip)] = "Cada cuánto se vuelven a aplicar los colores",
            [nameof(SecondsValueText)] = "{0} s",
            // Tray menu
            [nameof(TrayOpenMenuItem)] = "Abrir Afterglow",
            [nameof(TrayPauseMenuItem)] = "Pausar",
            [nameof(TrayResumeMenuItem)] = "Reanudar",
            [nameof(TrayPreviewMenuItem)] = "Vista previa del ciclo de 24 h",
            [nameof(PauseFor15MinutesChip)] = "15 min",
            [nameof(PauseFor1HourChip)] = "1 h",
            [nameof(PauseFor3HoursChip)] = "3 h",
            [nameof(PausedStateLabel)] = "En pausa",
            // Grayscale
            [nameof(TrayGrayscaleMenuItem)] = "Escala de grises",
            [nameof(ToggleGrayscaleHotkeyLabel)] = "Alternar escala de grises",
            [nameof(ToggleGrayscaleHotkeyTooltip)] =
                "Atajo global para activar/desactivar la escala de grises",
            [nameof(ToggleLightsPauseHotkeyLabel)] = "Pausar/reanudar luces Hue",
            [nameof(ToggleLightsPauseHotkeyTooltip)] =
                "Atajo global para pausar las luces Hue (de vuelta a como estaban) o reanudarlas",
            [nameof(GrayscaleCardTitle)] = "Escala de grises",
            [nameof(GrayscaleCardSubtitle)] =
                "Quita los colores de la pantalla, manualmente o según un horario.",
            [nameof(GrayscaleScheduleLabel)] = "Escala de grises automática",
            [nameof(GrayscaleScheduleTooltip)] =
                "Cuándo se activa la escala de grises por sí sola. Siempre se puede alternar manualmente, y una elección manual dura hasta el siguiente cambio del horario.",
            [nameof(GrayscaleScheduleOffOption)] = "Desactivada",
            [nameof(GrayscaleScheduleNightOption)] = "Solo de noche",
            [nameof(GrayscaleScheduleEveningAndNightOption)] = "Tarde y noche",
            [nameof(GrayscaleTemperatureShiftLabel)] =
                "Aplicar la temperatura de color en escala de grises",
            [nameof(GrayscaleTemperatureShiftTooltip)] =
                "Seguir aplicando la temperatura de color sobre la escala de grises, para un aspecto monocromo ámbar y cálido. Si está desactivado, la escala de grises usa un punto blanco neutro y el brillo se sigue aplicando.",
            [nameof(GrayscaleScheduleOnOption)] = "Activada",
            [nameof(TrayResumeGrayscaleMenuItem)] = "Reanudar escala de grises",
            [nameof(ActiveStateLabel)] = "Activo",
            [nameof(DashboardLightsFollowingText)] = "Luces que siguen · {0}",
            [nameof(DashboardTurnOnLightsText)] = "Encender {0}",
            [nameof(AllLightsOnText)] = "Todas encendidas",
            [nameof(CycleChartTitle)] = "Ciclo de 24 horas",
            [nameof(PreviewDayButton)] = "Vista previa 24 h",
            [nameof(ResetPageButton)] = "Restablecer página",
            [nameof(MinimizeTooltip)] = "Minimizar",
            [nameof(CloseSettingsTooltip)] = "Cerrar la configuración (los cambios se guardan)",
            [nameof(WallpaperTabName)] = "Fondo de cielo",
            [nameof(LiveLabel)] = "En vivo",
            [nameof(AccentNowText)] = "Ahora ({0}): {1}",
            [nameof(SkyWeatherHint)] =
                "Las nubes, la lluvia, la nieve, la niebla y la bruma siguen el tiempo actual donde estás.",
            [nameof(MultipleMonitorsCardTitle)] = "Varios monitores",
            [nameof(WallpaperSeparateLabel)] = "Un cielo en cada monitor",
            [nameof(WallpaperSeparateHint)] = "Cada pantalla tiene su propio cielo",
            [nameof(WallpaperSpanHint)] = "Un único horizonte continuo",
            [nameof(WindowsCardTitle)] = "Windows",
            [nameof(LockScreenMatchedHint)] = "Usa el cielo de la pantalla principal",
            [nameof(AccentColorMatchedHint)] =
                "La barra de tareas, Inicio y los acentos de las ventanas toman el color del cielo",
            [nameof(AccentThroughDayHint)] =
                "A lo largo del día, tal como se ve en tu pantalla tintada",
            [nameof(NightCardSubtitleWithoutEvening)] = "Del atardecer al amanecer",
            [nameof(StageLabel)] = "Fase",
            [nameof(GrayscaleTemperatureShiftHint)] =
                "Monocromo ámbar cálido; desactivado usa blanco neutro",
            [nameof(IdentifyLabel)] = "Identificar",
            [nameof(EveningUntilLabel)] = "Del atardecer a",
            [nameof(EveningSkippedText)] =
                "La hora de dormir ({0}) está hoy demasiado cerca del atardecer: la transición dura hasta las {1}, así que el ciclo pasa directamente del día a la noche.",
            [nameof(GrayscaleSummaryOffText)] =
                "Solo al activarlo desde el panel, la bandeja o un atajo",
            [nameof(GrayscaleSummaryRangeText)] = "De {0} a {1}",
            [nameof(GrayscaleSummaryAlwaysText)] = "Todo el tiempo",
            [nameof(AllDaySunDoesntSetText)] = "Todo el día de hoy: el sol no se pone",
            [nameof(NotTodaySunDoesntSetText)] = "Hoy no: el sol no se pone",
            [nameof(AllDaySunDoesntRiseText)] = "Todo el día de hoy: el sol no sale",
            [nameof(NotTodaySunDoesntRiseText)] = "Hoy no: el sol no sale",
            [nameof(BedtimeEveningOffNote)] =
                "La tarde está desactivada, así que la noche empieza al atardecer",
            [nameof(BedtimeNote)] = "Empieza la noche · igual que en Ciclo y colores",
            [nameof(SetByYouNote)] = "Definido por ti",
            [nameof(FromYourLocationNote)] = "Según tu ubicación",
            [nameof(SearchButton)] = "Buscar",
            [nameof(DetectButton)] = "Detectar",
            [nameof(AddLabel)] = "Añadir",
            [nameof(RemovePortTooltip)] = "Quitar este puerto",
            [nameof(StreamingPortPlaceholder)] = "Añade un puerto, p. ej. 27036",
            [nameof(StreamingPortInvalidText)] =
                "No es un puerto: {0} (los puertos van de 1 a 65535)",
            [nameof(HueLightOnOffOnlyText)] = "Solo encender/apagar",
            [nameof(HueLightNotRespondingShortText)] = "No responde",
            [nameof(HueLightChangedElsewhereText)] = "Cambiada en otro lugar",
            [nameof(HueLightNothingToFollowText)] = "Nada que seguir",
            [nameof(HueNeedsAttentionText)] = "Requiere atención",
            [nameof(HueNeedsAttentionCountText)] = "Requiere atención ({0})",
            [nameof(HueAllLightsFilter)] = "Todas",
            [nameof(HueNoLightsNeedAttentionText)] = "Todas las luces siguen con normalidad.",
            [nameof(HueLightsLabel)] = "Luces",
            [nameof(HueLightsHint)] = "Desmarca una luz para dejarla fuera.",
            [nameof(LocationInUseNamedText)] = "Usando {0} ({1}, {2})",
            [nameof(FollowLocationTooltip)] =
                "Seguir tu ubicación: detectarla por tu conexión a internet ahora, al iniciar y cada vez que el PC despierte (si viajas o te mudas). Haz clic de nuevo para dejar de seguirla, conservando la ubicación encontrada.",
        };
}
