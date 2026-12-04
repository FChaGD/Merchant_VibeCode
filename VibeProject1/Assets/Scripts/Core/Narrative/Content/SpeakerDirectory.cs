namespace Game.Core
{
    /// <summary>화자 Id → 이름·그림 키. 상행 대화·이벤트·휴식·오프닝·등장 연출이 같은 순서(고용 캐릭터 → 외부 인물)로 찾는다. 두 원천 모두 없을 수 있다.</summary>
    public sealed class SpeakerDirectory
    {
        private readonly ICharacterCatalogReader catalog;
        private readonly IEncounterContentReader content;

        public SpeakerDirectory(ICharacterCatalogReader catalog, IEncounterContentReader content)
        {
            this.catalog = catalog;
            this.content = content;
        }

        public string NameOf(string id)
        {
            if (catalog != null && catalog.TryGet(id, out var profile)) return profile.Name;
            return content != null && content.TryGetPerson(id, out var person) ? person.Name : null;
        }

        public string PortraitKeyOf(string id) => content != null && content.TryGetPerson(id, out var person) ? person.IllustrationKey : null;
    }
}
