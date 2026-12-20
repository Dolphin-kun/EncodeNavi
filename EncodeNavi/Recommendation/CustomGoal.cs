namespace EncodeNavi.Recommendation
{
    internal record CustomGoal(double TargetSize, SizeUnit TargetSizeUnit, int? MaxShortEdge)
    {
        public double TargetBytes => TargetSize * TargetSizeUnit.GetBytesPerUnit();

        public string TargetText => $"{TargetSize:0.##} {TargetSizeUnit}";
    }
}
