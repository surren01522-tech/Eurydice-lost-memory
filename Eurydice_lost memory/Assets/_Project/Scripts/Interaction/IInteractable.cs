namespace Eurydice.Gameplay.Interaction
{
    public interface IInteractable
    {
        bool CanInteract { get; }
        void Interact(PlayerInteractor actor);
    }
}
