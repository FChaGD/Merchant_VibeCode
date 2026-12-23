namespace Game.Core
{
    /// <summary>
    /// 유닛 그림을 어느 방식으로 재생할지(설계 153 §6.1) - 라이브러리 에셋에 값 하나로 둔다. 파츠 방식이 저조하면 이 값만 Frames로 돌려 되돌린다.
    /// 프레임 에셋은 파츠 확정 전까지 지우지 않는다(기획 152 §4.5).
    /// </summary>
    public enum UnitArtMode
    {
        Frames,
        Parts,
    }
}
