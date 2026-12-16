import EventKit
import Foundation

// PhoneBox calendar reader (PhoneBox Calendar.app/Contents/MacOS/PhoneBoxCalendar). Started by the PhoneBox agent, never by hand,
// and always through LaunchServices (`open -W -n -a "PhoneBox Calendar.app" --args ...`): macOS decides calendar access for the
// app that LaunchServices started, so a program started straight from the agent would be refused, and never asked.
//   PhoneBoxCalendar --authorize --result FILE
//                                  asks macOS for access to the calendars (the only mode that may show the question)
//   PhoneBoxCalendar --calendars --out FILE --result FILE
//                                  writes the calendars of this Mac: [{"id","title","account","color"}]
//   PhoneBoxCalendar --events FROM TO --out FILE --result FILE [ID ...]
//                                  writes the events between FROM and TO (Unix milliseconds) of the calendars named by ID:
//                                  [{"calendar","title","start","end","allDay","location"}]
// FILE gets the exit code, because `open` does not pass it on, and FILE.pid this program's process id as it starts.
// Exit codes: 0 done, 2 bad arguments, 3 not allowed, 5 no answer yet (the question is still open), 6 the file could not be written.
// Nothing is changed in the calendars: the program only reads them.

let arguments = CommandLine.arguments

func value(after flag: String) -> String? {
    guard let index = arguments.firstIndex(of: flag), index + 1 < arguments.count else { return nil }
    return arguments[index + 1]
}

// the agent ends this program by this id when it stops waiting for it (`open` is only the launcher)
if let file = value(after: "--result") { try? "\(getpid())".write(toFile: file + ".pid", atomically: true, encoding: .utf8) }

let store = EKEventStore()

func finish(_ status: Int32) -> Never {
    if let file = value(after: "--result") { try? "\(status)".write(toFile: file, atomically: true, encoding: .utf8) }
    exit(status)
}

func allowed() -> Int32 {
    let status = EKEventStore.authorizationStatus(for: .event)
    if #available(macOS 14.0, *) {
        switch status {
        case .fullAccess: return 0
        case .notDetermined: return 5
        default: return 3 // denied, restricted, or write-only access, which cannot read events
        }
    }
    switch status {
    case .authorized: return 0
    case .notDetermined: return 5
    default: return 3
    }
}

func hex(_ color: CGColor?) -> String? {
    guard let rgb = color?.converted(to: CGColorSpace(name: CGColorSpace.sRGB)!, intent: .defaultIntent, options: nil),
          let c = rgb.components, c.count >= 3 else { return nil }
    let byte = { (v: CGFloat) in Int((max(0, min(1, v)) * 255).rounded()) }
    return String(format: "#%02x%02x%02x", byte(c[0]), byte(c[1]), byte(c[2]))
}

/// An all-day event's day as the agent keeps it from iCalendar feeds: midnight UTC of the date in this Mac's time zone.
func floatingDay(_ date: Date, addingDays days: Int = 0) -> Int64 {
    var utc = Calendar(identifier: .gregorian)
    utc.timeZone = TimeZone(identifier: "UTC")!
    // the date in this Mac's time zone, read in the Gregorian calendar: Calendar.current can be Buddhist or Japanese, whose years
    // are not the Gregorian ones
    var local = Calendar(identifier: .gregorian)
    local.timeZone = TimeZone.current
    let parts = local.dateComponents([.year, .month, .day], from: date)
    let day = utc.date(byAdding: .day, value: days, to: utc.date(from: parts) ?? date) ?? date
    return Int64(day.timeIntervalSince1970 * 1000)
}

func millis(_ date: Date) -> Int64 { Int64(date.timeIntervalSince1970 * 1000) }

func write(_ json: Any) -> Never {
    guard let file = value(after: "--out"),
          let data = try? JSONSerialization.data(withJSONObject: json),
          (try? data.write(to: URL(fileURLWithPath: file), options: .atomic)) != nil else { finish(6) }
    finish(0)
}

if arguments.contains("--authorize") {
    if allowed() != 5 { finish(allowed()) }
    let answered = DispatchSemaphore(value: 0)
    var granted = false
    let done: (Bool, Error?) -> Void = { ok, _ in granted = ok; answered.signal() }
    if #available(macOS 14.0, *) { store.requestFullAccessToEvents(completion: done) } else { store.requestAccess(to: .event, completion: done) }
    if answered.wait(timeout: .now() + 150) == .timedOut { finish(5) }
    finish(granted ? 0 : 3)
}

let access = allowed()
if access != 0 { finish(access) }

if arguments.contains("--calendars") {
    write(store.calendars(for: .event).map { calendar -> [String: Any] in
        var item: [String: Any] = ["id": calendar.calendarIdentifier, "title": calendar.title, "account": calendar.source?.title ?? ""]
        if let color = hex(calendar.cgColor) { item["color"] = color }
        return item
    })
}

if let index = arguments.firstIndex(of: "--events"), index + 2 < arguments.count,
   let from = Double(arguments[index + 1]), let to = Double(arguments[index + 2]), to > from {
    let wanted = Set(arguments[(index + 3)...].filter { !$0.hasPrefix("--") && $0 != value(after: "--out") && $0 != value(after: "--result") })
    let calendars = store.calendars(for: .event).filter { wanted.contains($0.calendarIdentifier) }
    if calendars.isEmpty { write([Any]()) }
    let predicate = store.predicateForEvents(withStart: Date(timeIntervalSince1970: from / 1000),
                                             end: Date(timeIntervalSince1970: to / 1000), calendars: calendars)
    write(store.events(matching: predicate).map { event -> [String: Any] in
        var item: [String: Any] = [
            "calendar": event.calendar.calendarIdentifier,
            "title": event.title ?? "",
            // all-day: the first day and the day after the last one (EventKit ends them a second before midnight, or at it)
            "start": event.isAllDay ? floatingDay(event.startDate) : millis(event.startDate),
            "end": event.isAllDay ? floatingDay(event.endDate.addingTimeInterval(-1), addingDays: 1) : millis(event.endDate),
            "allDay": event.isAllDay,
        ]
        if let location = event.location, !location.isEmpty { item["location"] = location }
        return item
    })
}

finish(2)
