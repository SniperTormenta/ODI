using System;
using System.Collections.Generic;
using ODI.Core;

namespace ODI.Models
{
    public class Profile : ObservableObject
    {
        private string _name;
        private string _description;

        public string Id { get; set; }

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(); }
        }

        public string CreatedAt { get; set; }

        public List<ProfileEntry> Entries { get; set; }

        public Profile()
        {
            Id = Guid.NewGuid().ToString("N");
            Entries = new List<ProfileEntry>();
            CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }
    }

    public class ProfileEntry
    {
        /// <summary>
        /// Ссылка на SoftwareItem.Id из мастер-каталога
        /// </summary>
        public string SoftwareItemId { get; set; }

        /// <summary>
        /// Порядок установки внутри профиля (меньше = раньше)
        /// </summary>
        public int SortOrder { get; set; }

        /// <summary>
        /// Переопределение аргументов тихой установки для этого профиля.
        /// Если null — используются аргументы из мастер-каталога.
        /// </summary>
        public string OverrideArguments { get; set; }
    }
}
