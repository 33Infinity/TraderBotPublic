namespace BusinessObjects.Models {
    public class MovingAverage {
        public int Periods { get; set; }
        public double Value { get; set; }
        public static MovingAverage New(int anAmountOfPeriods, double aValue) => new MovingAverage(anAmountOfPeriods, aValue);
        private MovingAverage(int anAmountOfPeriods, double aValue) {
            Periods = anAmountOfPeriods;
            Value = aValue;
        }
    }
}
