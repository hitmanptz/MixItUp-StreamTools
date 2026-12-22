namespace StreamTools.Core
{
    public sealed class ToolUser
    {
        public string Id { get; private set; }
        public string Name { get; private set; }

        public ToolUser(string id, string name)
        {
            Id = id;
            Name = name;
        }
    }
}