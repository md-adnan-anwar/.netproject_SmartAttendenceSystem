# SmartAttendance Database ER Diagram

```mermaid
erDiagram
    AspNetUsers {
        string Id PK
        string FullName
        string Email
        string EnrollmentNumber UK
        bool IsActive
    }

    Courses {
        int Id PK
        string Code UK
        string Name
        string Description
        bool IsActive
        datetime CreatedAtUtc
    }

    Subjects {
        int Id PK
        int CourseId FK
        string Code UK
        string Name
        string FacultyId FK
        bool IsActive
        datetime CreatedAtUtc
    }

    StudentEnrollments {
        int Id PK
        string StudentId FK
        int SubjectId FK
        datetime EnrolledAtUtc
    }

    AttendanceSessions {
        int Id PK
        int SubjectId FK
        string FacultyId FK
        datetime StartedAtUtc
        datetime EndedAtUtc
        string Status
        int QrIntervalSeconds
        string Notes
    }

    QrTokens {
        int Id PK
        int AttendanceSessionId FK
        string TokenHash UK
        datetime CreatedAtUtc
        datetime ExpiresAtUtc
    }

    AttendanceRecords {
        int Id PK
        int AttendanceSessionId FK
        string StudentId FK
        datetime MarkedAtUtc
    }

    Courses ||--o{ Subjects : "has"
    AspNetUsers ||--o{ Subjects : "teaches (FacultyId)"
    AspNetUsers ||--o{ StudentEnrollments : "enrolls (StudentId)"
    Subjects ||--o{ StudentEnrollments : "contains"
    Subjects ||--o{ AttendanceSessions : "conducts"
    AspNetUsers ||--o{ AttendanceSessions : "starts (FacultyId)"
    AttendanceSessions ||--o{ QrTokens : "issues"
    AttendanceSessions ||--o{ AttendanceRecords : "records"
    AspNetUsers ||--o{ AttendanceRecords : "marks (StudentId)"
```
