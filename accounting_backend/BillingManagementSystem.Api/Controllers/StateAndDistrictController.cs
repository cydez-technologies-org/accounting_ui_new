using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class StateAndDistrictController : ControllerBase
    {
        private static readonly List<StateDistrictDto> StatesAndDistricts = new()
        {
            // Andhra Pradesh
            new StateDistrictDto
            {
                State = "Andhra Pradesh",
                Districts = new List<string> { "Anantapur", "Chittoor", "East Godavari", "Guntur", "Krishna", "Kurnool", "Nellore", "Prakasam", "Srikakulam", "Visakhapatnam", "Vizianagaram", "West Godavari", "YSR Kadapa", "Parvathipuram Manyam", "Alluri Sitharama Raju", "Anakapalli", "Kakinada", "Konaseema", "Eluru", "NTR", "Palnadu", "Bapatla", "Nandyal", "Annamayya", "Tirupati", "Sri Sathya Sai" }
            },
            // Arunachal Pradesh
            new StateDistrictDto
            {
                State = "Arunachal Pradesh",
                Districts = new List<string> { "Anjaw", "Changlang", "Dibang Valley", "East Kameng", "East Siang", "Kamle", "Kra Daadi", "Kurung Kumey", "Lepa Rada", "Lohit", "Longding", "Lower Dibang Valley", "Lower Siang", "Lower Subansiri", "Namsai", "Pakke Kessang", "Papum Pare", "Shi Yomi", "Siang", "Tawang", "Tirap", "Upper Siang", "Upper Subansiri", "West Kameng", "West Siang" }
            },
            // Assam
            new StateDistrictDto
            {
                State = "Assam",
                Districts = new List<string> { "Baksa", "Barpeta", "Biswanath", "Bongaigaon", "Cachar", "Charaideo", "Chirang", "Darrang", "Dhemaji", "Dhubri", "Dibrugarh", "Dima Hasao", "Goalpara", "Golaghat", "Hailakandi", "Hojai", "Jorhat", "Kamrup", "Kamrup Metropolitan", "Karbi Anglong", "Karimganj", "Kokrajhar", "Lakhimpur", "Majuli", "Morigaon", "Nagaon", "Nalbari", "Sivasagar", "Sonitpur", "South Salmara-Mankachar", "Tinsukia", "Udalguri", "West Karbi Anglong", "Bajali", "Tamulpur" }
            },
            // Bihar
            new StateDistrictDto
            {
                State = "Bihar",
                Districts = new List<string> { "Araria", "Arwal", "Aurangabad", "Banka", "Begusarai", "Bhagalpur", "Bhojpur", "Buxar", "Darbhanga", "East Champaran", "Gaya", "Gopalganj", "Jamui", "Jehanabad", "Kaimur", "Katihar", "Khagaria", "Kishanganj", "Lakhisarai", "Madhepura", "Madhubani", "Munger", "Muzaffarpur", "Nalanda", "Nawada", "Patna", "Purnia", "Rohtas", "Saharsa", "Samastipur", "Saran", "Sheikhpura", "Sheohar", "Sitamarhi", "Siwan", "Supaul", "Vaishali", "West Champaran" }
            },
            // Chhattisgarh
            new StateDistrictDto
            {
                State = "Chhattisgarh",
                Districts = new List<string> { "Balod", "Baloda Bazar", "Balrampur", "Bastar", "Bemetara", "Bijapur", "Bilaspur", "Dantewada", "Dhamtari", "Durg", "Gariaband", "Gaurela-Pendra-Marwahi", "Janjgir-Champa", "Jashpur", "Kabirdham", "Kanker", "Kondagaon", "Korba", "Koriya", "Mahasamund", "Mungeli", "Narayanpur", "Raigarh", "Raipur", "Rajnandgaon", "Sukma", "Surajpur", "Surguja", "Manendragarh-Chirmiri-Bharatpur", "Mohla-Manpur-Ambagarh Chowki", "Sarangarh-Bilaigarh", "Khairagarh-Chhuikhadan-Gandai", "Sakti" }
            },
            // Goa
            new StateDistrictDto
            {
                State = "Goa",
                Districts = new List<string> { "North Goa", "South Goa" }
            },
            // Gujarat
            new StateDistrictDto
            {
                State = "Gujarat",
                Districts = new List<string> { "Ahmedabad", "Amreli", "Anand", "Aravalli", "Banaskantha", "Bharuch", "Bhavnagar", "Botad", "Chhota Udaipur", "Dahod", "Dang", "Devbhoomi Dwarka", "Gandhinagar", "Gir Somnath", "Jamnagar", "Junagadh", "Kheda", "Kutch", "Mahisagar", "Mehsana", "Morbi", "Narmada", "Navsari", "Panchmahal", "Patan", "Porbandar", "Rajkot", "Sabarkantha", "Surat", "Surendranagar", "Tapi", "Vadodara", "Valsad" }
            },
            // Haryana
            new StateDistrictDto
            {
                State = "Haryana",
                Districts = new List<string> { "Ambala", "Bhiwani", "Charkhi Dadri", "Faridabad", "Fatehabad", "Gurugram", "Hisar", "Jhajjar", "Jind", "Kaithal", "Karnal", "Kurukshetra", "Mahendragarh", "Nuh", "Palwal", "Panchkula", "Panipat", "Rewari", "Rohtak", "Sirsa", "Sonipat", "Yamunanagar" }
            },
            // Himachal Pradesh
            new StateDistrictDto
            {
                State = "Himachal Pradesh",
                Districts = new List<string> { "Bilaspur", "Chamba", "Hamirpur", "Kangra", "Kinnaur", "Kullu", "Lahaul and Spiti", "Mandi", "Shimla", "Sirmaur", "Solan", "Una" }
            },
            // Jharkhand
            new StateDistrictDto
            {
                State = "Jharkhand",
                Districts = new List<string> { "Bokaro", "Chatra", "Deoghar", "Dhanbad", "Dumka", "East Singhbhum", "Garhwa", "Giridih", "Godda", "Gumla", "Hazaribagh", "Jamtara", "Khunti", "Koderma", "Latehar", "Lohardaga", "Pakur", "Palamu", "Ramgarh", "Ranchi", "Sahebganj", "Seraikela Kharsawan", "Simdega", "West Singhbhum" }
            },
            // Karnataka
            new StateDistrictDto
            {
                State = "Karnataka",
                Districts = new List<string> { "Bagalkot", "Ballari", "Belagavi", "Bengaluru Rural", "Bengaluru Urban", "Bidar", "Chamarajanagar", "Chikballapur", "Chikkamagaluru", "Chitradurga", "Dakshina Kannada", "Davanagere", "Dharwad", "Gadag", "Hassan", "Haveri", "Kalaburagi", "Kodagu", "Kolar", "Koppal", "Mandya", "Mysuru", "Raichur", "Ramanagara", "Shivamogga", "Tumakuru", "Udupi", "Uttara Kannada", "Vijayapura", "Yadgir", "Vijayanagara" }
            },
            // Kerala
            new StateDistrictDto
            {
                State = "Kerala",
                Districts = new List<string> { "Alappuzha", "Ernakulam", "Idukki", "Kannur", "Kasaragod", "Kollam", "Kottayam", "Kozhikode", "Malappuram", "Palakkad", "Pathanamthitta", "Thiruvananthapuram", "Thrissur", "Wayanad" }
            },
            // Madhya Pradesh
            new StateDistrictDto
            {
                State = "Madhya Pradesh",
                Districts = new List<string> { "Agar Malwa", "Alirajpur", "Anuppur", "Ashoknagar", "Balaghat", "Barwani", "Betul", "Bhind", "Bhopal", "Burhanpur", "Chhatarpur", "Chhindwara", "Damoh", "Datia", "Dewas", "Dhar", "Dindori", "Guna", "Gwalior", "Harda", "Hoshangabad", "Indore", "Jabalpur", "Jhabua", "Katni", "Khandwa", "Khargone", "Mandla", "Mandsaur", "Morena", "Narsinghpur", "Neemuch", "Panna", "Raisen", "Rajgarh", "Ratlam", "Rewa", "Sagar", "Satna", "Sehore", "Seoni", "Shahdol", "Shajapur", "Sheopur", "Shivpuri", "Sidhi", "Singrauli", "Tikamgarh", "Ujjain", "Umaria", "Vidisha", "Niwari", "Mauganj" }
            },
            // Maharashtra
            new StateDistrictDto
            {
                State = "Maharashtra",
                Districts = new List<string> { "Ahmednagar", "Akola", "Amravati", "Aurangabad", "Beed", "Bhandara", "Buldhana", "Chandrapur", "Dhule", "Gadchiroli", "Gondia", "Hingoli", "Jalgaon", "Jalna", "Kolhapur", "Latur", "Mumbai City", "Mumbai Suburban", "Nagpur", "Nanded", "Nandurbar", "Nashik", "Osmanabad", "Palghar", "Parbhani", "Pune", "Raigad", "Ratnagiri", "Sangli", "Satara", "Sindhudurg", "Solapur", "Thane", "Wardha", "Washim", "Yavatmal" }
            },
            // Manipur
            new StateDistrictDto
            {
                State = "Manipur",
                Districts = new List<string> { "Bishnupur", "Chandel", "Churachandpur", "Imphal East", "Imphal West", "Jiribam", "Kakching", "Kamjong", "Kangpokpi", "Noney", "Pherzawl", "Senapati", "Tamenglong", "Tengnoupal", "Thoubal", "Ukhrul" }
            },
            // Meghalaya
            new StateDistrictDto
            {
                State = "Meghalaya",
                Districts = new List<string> { "East Garo Hills", "East Jaintia Hills", "East Khasi Hills", "North Garo Hills", "Ri Bhoi", "South Garo Hills", "South West Garo Hills", "South West Khasi Hills", "West Garo Hills", "West Jaintia Hills", "West Khasi Hills", "Eastern West Khasi Hills" }
            },
            // Mizoram
            new StateDistrictDto
            {
                State = "Mizoram",
                Districts = new List<string> { "Aizawl", "Champhai", "Hnahthial", "Khawzawl", "Kolasib", "Lawngtlai", "Lunglei", "Mamit", "Saiha", "Saitual", "Serchhip" }
            },
            // Nagaland
            new StateDistrictDto
            {
                State = "Nagaland",
                Districts = new List<string> { "Chümoukedima", "Dimapur", "Kiphire", "Kohima", "Longleng", "Mokokchung", "Mon", "Niuland", "Noklak", "Peren", "Phek", "Shamator", "Tseminyu", "Tuensang", "Wokha", "Zunheboto" }
            },
            // Odisha
            new StateDistrictDto
            {
                State = "Odisha",
                Districts = new List<string> { "Angul", "Balangir", "Balasore", "Bargarh", "Bhadrak", "Boudh", "Cuttack", "Deogarh", "Dhenkanal", "Gajapati", "Ganjam", "Jagatsinghpur", "Jajpur", "Jharsuguda", "Kalahandi", "Kandhamal", "Kendrapara", "Kendujhar", "Khordha", "Koraput", "Malkangiri", "Mayurbhanj", "Nabarangpur", "Nayagarh", "Nuapada", "Puri", "Rayagada", "Sambalpur", "Subarnapur", "Sundargarh" }
            },
            // Punjab
            new StateDistrictDto
            {
                State = "Punjab",
                Districts = new List<string> { "Amritsar", "Barnala", "Bathinda", "Faridkot", "Fatehgarh Sahib", "Fazilka", "Ferozepur", "Gurdaspur", "Hoshiarpur", "Jalandhar", "Kapurthala", "Ludhiana", "Malerkotla", "Mansa", "Moga", "Mohali", "Muktsar", "Pathankot", "Patiala", "Rupnagar", "Sangrur", "Shaheed Bhagat Singh Nagar", "Tarn Taran" }
            },
            // Rajasthan
            new StateDistrictDto
            {
                State = "Rajasthan",
                Districts = new List<string> { "Ajmer", "Alwar", "Banswara", "Baran", "Barmer", "Bharatpur", "Bhilwara", "Bikaner", "Bundi", "Chittorgarh", "Churu", "Dausa", "Dholpur", "Dungarpur", "Hanumangarh", "Jaipur", "Jaisalmer", "Jalore", "Jhalawar", "Jhunjhunu", "Jodhpur", "Karauli", "Kota", "Nagaur", "Pali", "Pratapgarh", "Rajsamand", "Sawai Madhopur", "Sikar", "Sirohi", "Sri Ganganagar", "Tonk", "Udaipur", "Anupgarh", "Balotra", "Beawar", "Deedwana-Kuchaman", "Dudu", "Gangapur City", "Jaipur Rural", "Jodhpur Rural", "Kekri", "Khairthal-Tijara", "Kotputli-Behror", "Neem Ka Thana", "Phalodi", "Salumbar", "Sanchore", "Shahpura" }
            },
            // Sikkim
            new StateDistrictDto
            {
                State = "Sikkim",
                Districts = new List<string> { "East Sikkim", "North Sikkim", "South Sikkim", "West Sikkim", "Pakyong", "Soreng" }
            },
            // Tamil Nadu
            new StateDistrictDto
            {
                State = "Tamil Nadu",
                Districts = new List<string> { "Ariyalur", "Chengalpattu", "Chennai", "Coimbatore", "Cuddalore", "Dharmapuri", "Dindigul", "Erode", "Kallakurichi", "Kanchipuram", "Kanyakumari", "Karur", "Krishnagiri", "Madurai", "Mayiladuthurai", "Nagapattinam", "Namakkal", "Nilgiris", "Perambalur", "Pudukkottai", "Ramanathapuram", "Ranipet", "Salem", "Sivaganga", "Tenkasi", "Thanjavur", "Theni", "Thoothukudi", "Tiruchirappalli", "Tirunelveli", "Tirupathur", "Tiruppur", "Tiruvallur", "Tiruvannamalai", "Tiruvarur", "Vellore", "Viluppuram", "Virudhunagar" }
            },
            // Telangana
            new StateDistrictDto
            {
                State = "Telangana",
                Districts = new List<string> { "Adilabad", "Bhadradri Kothagudem", "Hyderabad", "Jagtial", "Jangaon", "Jayashankar Bhupalpally", "Jogulamba Gadwal", "Kamareddy", "Karimnagar", "Khammam", "Komaram Bheem", "Mahabubabad", "Mahabubnagar", "Mancherial", "Medak", "Medchal-Malkajgiri", "Mulugu", "Nagarkurnool", "Nalgonda", "Narayanpet", "Nirmal", "Nizamabad", "Peddapalli", "Rajanna Sircilla", "Ranga Reddy", "Sangareddy", "Siddipet", "Suryapet", "Vikarabad", "Wanaparthy", "Warangal Rural", "Warangal Urban", "Yadadri Bhuvanagiri" }
            },
            // Tripura
            new StateDistrictDto
            {
                State = "Tripura",
                Districts = new List<string> { "Dhalai", "Gomati", "Khowai", "North Tripura", "Sepahijala", "South Tripura", "Unakoti", "West Tripura" }
            },
            // Uttar Pradesh
            new StateDistrictDto
            {
                State = "Uttar Pradesh",
                Districts = new List<string> { "Agra", "Aligarh", "Ambedkar Nagar", "Amethi", "Amroha", "Auraiya", "Ayodhya", "Azamgarh", "Baghpat", "Bahraich", "Ballia", "Balrampur", "Banda", "Barabanki", "Bareilly", "Basti", "Bhadohi", "Bijnor", "Budaun", "Bulandshahr", "Chandauli", "Chitrakoot", "Deoria", "Etah", "Etawah", "Farrukhabad", "Fatehpur", "Firozabad", "Gautam Buddha Nagar", "Ghaziabad", "Ghazipur", "Gonda", "Gorakhpur", "Hamirpur", "Hapur", "Hardoi", "Hathras", "Jalaun", "Jaunpur", "Jhansi", "Kannauj", "Kanpur Dehat", "Kanpur Nagar", "Kasganj", "Kaushambi", "Kheri", "Kushinagar", "Lalitpur", "Lucknow", "Maharajganj", "Mahoba", "Mainpuri", "Mathura", "Mau", "Meerut", "Mirzapur", "Moradabad", "Muzaffarnagar", "Pilibhit", "Pratapgarh", "Prayagraj", "Raebareli", "Rampur", "Saharanpur", "Sambhal", "Sant Kabir Nagar", "Shahjahanpur", "Shamli", "Shravasti", "Siddharthnagar", "Sitapur", "Sonbhadra", "Sultanpur", "Unnao", "Varanasi" }
            },
            // Uttarakhand
            new StateDistrictDto
            {
                State = "Uttarakhand",
                Districts = new List<string> { "Almora", "Bageshwar", "Chamoli", "Champawat", "Dehradun", "Haridwar", "Nainital", "Pauri Garhwal", "Pithoragarh", "Rudraprayag", "Tehri Garhwal", "Udham Singh Nagar", "Uttarkashi" }
            },
            // West Bengal
            new StateDistrictDto
            {
                State = "West Bengal",
                Districts = new List<string> { "Alipurduar", "Bankura", "Birbhum", "Cooch Behar", "Dakshin Dinajpur", "Darjeeling", "Hooghly", "Howrah", "Jalpaiguri", "Jhargram", "Kalimpong", "Kolkata", "Malda", "Murshidabad", "Nadia", "North 24 Parganas", "Paschim Bardhaman", "Paschim Medinipur", "Purba Bardhaman", "Purba Medinipur", "Purulia", "South 24 Parganas", "Uttar Dinajpur" }
            },
            // Union Territories
            new StateDistrictDto
            {
                State = "Andaman and Nicobar Islands",
                Districts = new List<string> { "Nicobar", "North and Middle Andaman", "South Andaman" }
            },
            new StateDistrictDto
            {
                State = "Chandigarh",
                Districts = new List<string> { "Chandigarh" }
            },
            new StateDistrictDto
            {
                State = "Dadra and Nagar Haveli and Daman and Diu",
                Districts = new List<string> { "Dadra and Nagar Haveli", "Daman", "Diu" }
            },
            new StateDistrictDto
            {
                State = "Delhi",
                Districts = new List<string> { "Central Delhi", "East Delhi", "New Delhi", "North Delhi", "North East Delhi", "North West Delhi", "Shahdara", "South Delhi", "South East Delhi", "South West Delhi", "West Delhi" }
            },
            new StateDistrictDto
            {
                State = "Jammu and Kashmir",
                Districts = new List<string> { "Anantnag", "Bandipora", "Baramulla", "Budgam", "Doda", "Ganderbal", "Jammu", "Kathua", "Kishtwar", "Kulgam", "Kupwara", "Poonch", "Pulwama", "Rajouri", "Ramban", "Reasi", "Samba", "Shopian", "Srinagar", "Udhampur" }
            },
            new StateDistrictDto
            {
                State = "Ladakh",
                Districts = new List<string> { "Kargil", "Leh" }
            },
            new StateDistrictDto
            {
                State = "Lakshadweep",
                Districts = new List<string> { "Lakshadweep" }
            },
            new StateDistrictDto
            {
                State = "Puducherry",
                Districts = new List<string> { "Karaikal", "Mahe", "Puducherry", "Yanam" }
            }
        };

        /// <summary>
        /// Get all Indian states (names only)
        /// </summary>
        [HttpGet("states")]
        public ActionResult<IEnumerable<string>> GetAllStates()
        {
            var states = StatesAndDistricts.Select(s => s.State).ToList();
            return Ok(states);
        }

        /// <summary>
        /// Get all Indian states and their districts
        /// </summary>
        [HttpGet]
        public ActionResult<IEnumerable<StateDistrictDto>> GetAll()
        {
            return Ok(StatesAndDistricts);
        }

        /// <summary>
        /// Get districts by state name
        /// </summary>
        [HttpGet("{stateName}")]
        public ActionResult<IEnumerable<string>> GetByState(string stateName)
        {
            var state = StatesAndDistricts.FirstOrDefault(s => 
                s.State.Equals(stateName, StringComparison.OrdinalIgnoreCase));
            
            if (state == null)
                return NotFound(new { message = $"State '{stateName}' not found" });
            
            return Ok(state.Districts);
        }
    }

    public class StateDistrictDto
    {
        public string State { get; set; } = string.Empty;
        public List<string> Districts { get; set; } = new();
    }
}
