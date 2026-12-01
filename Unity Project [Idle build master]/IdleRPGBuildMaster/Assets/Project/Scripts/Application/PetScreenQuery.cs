using IBM.Domain;

namespace IBM.Application
{
    public sealed partial class GameSession
    {
        public PetCatalog PetContent => _petCatalog;
    }
}
