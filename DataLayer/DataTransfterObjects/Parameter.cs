using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DataTransfterObjects {
    public class Parameter {
        public string Name { get; set; }
        public object Value { get; set; }
        public static Parameter New(string aName, object aValue) => new Parameter(aName, aValue);
        private Parameter(string aName, object aValue) { 
            Name = aName;
            Value = aValue;
        }
    }
}
