namespace RealmPortal.Web.Services;

public static class MovementPresentation
{
    public static string Status(string status)=>status switch{
        "invitation"=>"Célaccount csatlakozására vár","review"=>"Jóváhagyásra vár","approved"=>"Mindkét account jóváhagyta",
        "executing"=>"Feldolgozás alatt","completed"=>"Befejezve","cancelled"=>"Visszavonva","expired"=>"Lejárt",_=>"Ellenőrzés szükséges"
    };
}
