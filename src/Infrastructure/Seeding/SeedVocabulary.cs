namespace RequestsSystem.Infrastructure.Seeding;

/// <summary>
/// Word lists for realistic, searchable test data in English and Hebrew.
/// Changing these lists changes the generated data (and the recorded performance numbers).
/// </summary>
internal static class SeedVocabulary
{
    public static readonly string[] EnglishTitleTemplates =
    [
        "Request to update {0}",
        "Problem with {0}",
        "Question about {0}",
        "Access request: {0}",
        "Missing {0}",
        "Change details of {0}",
        "Approval needed for {0}",
        "Error in {0}",
    ];

    public static readonly string[] EnglishTitleSubjects =
    [
        "payroll report", "employee portal", "invoice", "salary slip", "tax form 106",
        "pension fund", "work permit", "training budget", "vacation balance", "health insurance",
        "parking permit", "laptop", "VPN access", "contract renewal", "overtime approval",
        "attendance report", "travel expenses", "employment certificate", "bank details", "sick leave",
    ];

    public static readonly string[] HebrewTitleTemplates =
    [
        "בקשה לעדכון {0}",
        "בעיה ב{0}",
        "שאלה לגבי {0}",
        "בקשת גישה ל{0}",
        "חסר {0}",
        "אישור נדרש עבור {0}",
    ];

    public static readonly string[] HebrewTitleSubjects =
    [
        "תלוש שכר", "טופס 106", "קרן פנסיה", "דוח נוכחות", "אישור העסקה",
        "ביטוח בריאות", "חשבונית", "הסכם עבודה", "שעות נוספות", "ימי חופשה",
        "החזר הוצאות", "פרטי בנק",
    ];

    public static readonly string[] Months =
    [
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    ];

    public static readonly string[] EnglishOrganizationFirst =
    [
        "Northwind", "Blue River", "Galil", "Carmel", "Negev", "Orion", "Summit", "Cedar",
        "Harbor", "Atlas", "Pioneer", "Silverline", "Greenfield", "Redwood", "Lighthouse", "Meridian",
    ];

    public static readonly string[] EnglishOrganizationSecond =
    [
        "Logistics", "Systems", "Foods", "Construction", "Health", "Software",
        "Textiles", "Energy", "Retail", "Consulting", "Security", "Media",
    ];

    public static readonly string[] EnglishOrganizationSuffix = ["Ltd", "Inc", "Group", "& Co"];

    public static readonly string[] HebrewOrganizationPrefix = ["חברת", "עמותת", "קבוצת", "מפעלי", "רשת"];

    public static readonly string[] HebrewOrganizationName =
    [
        "השרון", "הגליל", "הכרמל", "אור", "תמר", "גפן", "נגב", "ים", "אלון", "שקד", "רימון", "ארז",
    ];

    public static readonly string[] HebrewOrganizationSuffix = ["", " בע\"מ"];

    /// <summary>40 handlers; a few in Hebrew script.</summary>
    public static readonly string[] Handlers =
    [
        "Noa Levi", "Yossi Mizrahi", "Dana Cohen", "Avi Peretz", "Michal Biton", "Eitan Friedman",
        "Tamar Azoulay", "Omer Katz", "Shira Dahan", "Ido Shapiro", "Maya Ben David", "Lior Avraham",
        "Yael Malka", "Roni Golan", "Itay Ohana", "Noam Segal", "Hila Amar", "Gal Rosen",
        "Adi Weiss", "Tomer Hadad", "Keren Levy", "Amit Sasson", "Inbal Gabay", "Ron Klein",
        "Sarah Miller", "David Brown", "Emma Wilson", "James Taylor", "Olivia Davis", "Daniel Moore",
        "Liam Jackson", "Ava Martin", "Ethan White", "Mia Harris",
        "מיכל אברהם", "יוסי כהן", "רונית לוי", "אבי מזרחי", "נועה פרץ", "דני ביטון",
    ];
}
