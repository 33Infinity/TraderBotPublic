namespace BusinessObjects {
    public abstract class BusinessObject<T> {
        public abstract void Save();
        public abstract void Delete();
        public abstract void Update();
    }
}