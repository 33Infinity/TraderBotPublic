namespace Trader.Models {
    public class Address : Model {
        private Address(string aCurrencyName, string anAddressLocation) {
            Currency = aCurrencyName;
            Location = anAddressLocation;
        }

        public static Address New(string aCurrencyName, string anAddressLocation) => new Address(aCurrencyName, anAddressLocation);

        public string Currency { get; set; }
        public string Location { get; set; }
    }
}