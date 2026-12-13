// SUPERSEDED by GX (_ExitEngine / _GenericExit, specs/generic-exit-manager-spec.md); kept for reproducibility, not deleted
namespace PowerLanguage.Strategy
{
    [IOGMode(IOGMode.Disabled)]
    public class _Stops_And_Targets : SignalObject
    {
        public _Stops_And_Targets(object ctx) :
            base(ctx)
        {
            StopLossAmt = 1;
            ProfitTargetAmt = 5;
            IsPerContractOption = true;
        }

        [Input]
        public bool IsPerContractOption { get; set; }

        [Input]
        public double ProfitTargetAmt { get; set; }

        [Input]
        public double StopLossAmt { get; set; }

        [Input]
        public double BreakEvenFloorAmt { get; set; }

        [Input]
        public double DollarTrailingAmt { get; set; }

        [Input]
        public double PctTrailingFloorAmt { get; set; }

        /// <summary>Percent trailing distance as a fraction, 0 to 1 with 1 = 100% (0.02 = 2%; Ettienne 2026-12-09). 0 turns the percent trail off.</summary>
        [Input]
        public double PctTrailingPct { get; set; }

        [Input]
        public bool IsSetExitOnClose { get; set; }


        protected override void CalcBar(){
            CurSpecOrdersMode = IsPerContractOption ? ESpecOrdersMode.PerContract : ESpecOrdersMode.PerPosition;
            
            if (PublicFunctions.DoubleGreater(ProfitTargetAmt, 0)){
                GenerateProfitTarget(ProfitTargetAmt);
            }
            if (PublicFunctions.DoubleGreater(StopLossAmt, 0)){
                GenerateStopLoss(StopLossAmt);
            }
            if (PublicFunctions.DoubleGreater(BreakEvenFloorAmt, 0)){
                GenerateBreakEven(BreakEvenFloorAmt);
            }
            if (PublicFunctions.DoubleGreater(DollarTrailingAmt, 0)){
                GenerateDollarTrailing(DollarTrailingAmt);
            }
            if (PublicFunctions.DoubleGreater(PctTrailingFloorAmt, 0) 
                &&PublicFunctions.DoubleGreater(PctTrailingPct, 0)){
                GeneratePercentTrailing(PctTrailingFloorAmt, PctTrailingPct * 100);   // the MultiCharts API takes a percent (2 = 2%); the Input is a fraction
            }
            if (IsSetExitOnClose){
                GenerateExitOnClose();
            }
        }
    }
}