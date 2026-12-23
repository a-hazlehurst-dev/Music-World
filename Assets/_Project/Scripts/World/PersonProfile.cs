using UnityEngine;

namespace MusicWorld.World
{
    public enum Gender
    {
        Male,
        Female
    }

    /// <summary>Why a passer-by is out today. Hidden from the player; it shapes how they walk and listen.</summary>
    public enum Agenda
    {
        Commuting,      // in a hurry, little patience
        Shopping,
        LunchBreak,
        Sightseeing,    // strolls slowly, happy to stop
        MeetingFriends,
        Errands,        // a bit rushed
        DogWalk,
        AfternoonStroll // in no rush at all
    }

    /// <summary>
    /// Who a passer-by is: name, age, gender and agenda. None of it is shown to the player for now;
    /// it's visible in the Unity Hierarchy (the object's name) for testing.
    /// </summary>
    public sealed class PersonProfile
    {
        public string Name;
        public int Age;
        public Gender Gender;
        public Agenda Agenda;

        static readonly string[] MaleNames =
        {
            "Tom", "Raj", "Owen", "Marcus", "Leo", "Sam", "Ibrahim", "Callum", "Theo", "Kwame",
            "Danny", "Finn", "Arjun", "Reggie", "Hugo", "Malik", "Joe", "Stefan", "Ollie", "Ewan"
        };

        static readonly string[] FemaleNames =
        {
            "Amira", "Chloe", "Priya", "Grace", "Zoe", "Hannah", "Nia", "Ellie", "Sofia", "Maya",
            "Jess", "Aisha", "Rosie", "Lena", "Freya", "Imani", "Kate", "Yasmin", "Beth", "Ruby"
        };

        /// <summary>Surnames: a mix you'd hear in a British town.</summary>
        static readonly string[] Surnames =
        {
            "Smith", "Jones", "Taylor", "Brown", "Williams", "Wilson", "Evans", "Thomas", "Roberts", "Walker",
            "Wright", "Hughes", "Green", "Hall", "Wood", "Clarke", "Patel", "Khan", "Ahmed", "Singh",
            "Shah", "Begum", "Hussain", "Okafor", "Mensah", "Adeyemi", "Campbell", "Murphy", "O'Brien", "Kelly",
            "MacDonald", "Fraser", "Nowak", "Kowalski", "Rossi", "Silva", "Chen", "Nguyen", "Fletcher", "Baker",
            "Turner", "Cooper", "Ward", "Morgan", "Price", "Bennett", "Hart", "Lloyd", "Sharma", "Ali"
        };

        public static PersonProfile Random()
        {
            var p = new PersonProfile();
            p.Gender = UnityEngine.Random.value < 0.5f ? Gender.Male : Gender.Female;
            p.Name = (p.Gender == Gender.Male ? Pick(MaleNames) : Pick(FemaleNames)) + " " + Pick(Surnames);

            // Mostly adults; a few teens and older folk.
            float a = UnityEngine.Random.value;
            p.Age = a < 0.12f ? UnityEngine.Random.Range(14, 18)
                : a < 0.8f ? UnityEngine.Random.Range(18, 55)
                : UnityEngine.Random.Range(55, 86);

            p.Agenda = (Agenda)UnityEngine.Random.Range(0, System.Enum.GetValues(typeof(Agenda)).Length);
            return p;
        }

        /// <summary>How fast they walk compared to normal.</summary>
        public float SpeedFactor
        {
            get
            {
                float f;
                switch (Agenda)
                {
                    case Agenda.Commuting: f = 1.3f; break;
                    case Agenda.Errands: f = 1.15f; break;
                    case Agenda.Sightseeing: f = 0.8f; break;
                    case Agenda.AfternoonStroll: f = 0.75f; break;
                    case Agenda.DogWalk: f = 0.9f; break;
                    default: f = 1f; break;
                }
                if (Age >= 70) f *= 0.85f;
                return f;
            }
        }

        /// <summary>How long they put up with a style they don't like, compared to normal.</summary>
        public float PatienceFactor
        {
            get
            {
                switch (Agenda)
                {
                    case Agenda.Commuting: return 0.6f;
                    case Agenda.Errands: return 0.8f;
                    case Agenda.Sightseeing: return 1.5f;
                    case Agenda.AfternoonStroll: return 1.4f;
                    case Agenda.LunchBreak: return 1.2f;
                    default: return 1f;
                }
            }
        }

        /// <summary>Chance they're heading into a shop or pub on this street (where there are doors).</summary>
        public float GoesIndoorsChance
        {
            get
            {
                switch (Agenda)
                {
                    case Agenda.LunchBreak:
                    case Agenda.Errands:
                    case Agenda.Shopping: return 0.6f;
                    case Agenda.MeetingFriends: return 0.2f;
                    case Agenda.Commuting: return 0f;
                    default: return 0.05f;
                }
            }
        }

        /// <summary>Chance they stop at some scenery on their way (a bench, a tree, a bin, a shop window...).</summary>
        public float StopChance
        {
            get
            {
                switch (Agenda)
                {
                    case Agenda.LunchBreak: return 0.6f;
                    case Agenda.Sightseeing: return 0.6f;
                    case Agenda.AfternoonStroll: return 0.55f;
                    case Agenda.Shopping: return 0.5f;
                    case Agenda.DogWalk: return 0.5f;
                    case Agenda.MeetingFriends: return 0.3f;
                    case Agenda.Errands: return 0.2f;
                    default: return 0.1f; // commuters
                }
            }
        }

        /// <summary>How much they're drawn to each kind of scenery (higher = more likely).</summary>
        public float StopWeight(VenueScene.InterestKind kind)
        {
            // At the stations: commuters (the default agenda) and sightseers check the map or buy a ticket.
            if (kind == VenueScene.InterestKind.Tickets)
                return Agenda == Agenda.Sightseeing || Agenda == Agenda.MeetingFriends ? 2f : Agenda == Agenda.Errands ? 1.5f : Agenda == Agenda.Shopping || Agenda == Agenda.DogWalk ? 0.3f : 4f;
            if (kind == VenueScene.InterestKind.Map)
                return Agenda == Agenda.Sightseeing ? 4f : Agenda == Agenda.MeetingFriends ? 2f : Agenda == Agenda.DogWalk ? 0.2f : 1f;
            switch (Agenda)
            {
                case Agenda.LunchBreak:
                    return kind == VenueScene.InterestKind.Bench ? 5f : kind == VenueScene.InterestKind.Vending ? 2f : kind == VenueScene.InterestKind.Bin ? 1f : 0.2f;
                case Agenda.Shopping:
                    return kind == VenueScene.InterestKind.ShopWindow ? 5f : kind == VenueScene.InterestKind.Stall ? 4f : kind == VenueScene.InterestKind.Bin ? 1f : 0.2f;
                case Agenda.Sightseeing:
                    return kind == VenueScene.InterestKind.Tree ? 4f : kind == VenueScene.InterestKind.ShopWindow ? 2f : kind == VenueScene.InterestKind.Bench ? 1f : 0.3f;
                case Agenda.AfternoonStroll:
                    return kind == VenueScene.InterestKind.Tree ? 3f : kind == VenueScene.InterestKind.Bench ? 2f : 0.5f;
                case Agenda.DogWalk:
                    return kind == VenueScene.InterestKind.Tree ? 5f : kind == VenueScene.InterestKind.Bin ? 2f : 0.2f;
                case Agenda.MeetingFriends:
                    return kind == VenueScene.InterestKind.Bench ? 2f : kind == VenueScene.InterestKind.Vending ? 1.5f : 1f;
                case Agenda.Errands:
                    return kind == VenueScene.InterestKind.Bin ? 2f : kind == VenueScene.InterestKind.Stall ? 2f : 0.5f;
                default:
                    return kind == VenueScene.InterestKind.Bin || kind == VenueScene.InterestKind.Vending ? 2f : 0.2f;
            }
        }

        public override string ToString() => $"{Name}, {Age}, {Agenda}";

        static string Pick(string[] names) => names[UnityEngine.Random.Range(0, names.Length)];
    }
}
