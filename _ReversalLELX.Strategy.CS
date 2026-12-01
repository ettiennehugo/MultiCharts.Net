using System;
using System.Drawing;
using System.Linq;
using PowerLanguage.Function;
using ATCenterProxy.interop;

namespace PowerLanguage.Strategy {
    public class _ReversalLELX : SignalObject {
        //constants

        
        //types


        //properties


        //attribute
        private IOrderMarket m_le;

        //interface methods
        public _ReversalLELX(object _ctx):base(_ctx){}

        protected override void Create() {
            // create variable objects, function objects, order objects etc.
            m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, EOrderAction.Buy));
        }

        protected override void StartCalc() {
            // assign inputs 
            // RB-17: SignalObject has no trace(); Output.WriteLine is the Info-level note
            Output.WriteLine("_ReversalLELX: template signal with no entry logic - it sends no orders");
        }

        protected override void CalcBar(){
            // strategy logic 
            // Entry: none (template) - RB-17: the unconditional m_le.Send() bought on every bar
        }

        //methods


    }
}