using System.Collections.Generic;
using System.Windows;

namespace Tools.CppExpertSkill
{
    public partial class NextExpertDialog : Window
    {
        public string SelectedExpert { get; private set; }

        public NextExpertDialog(IEnumerable<string> suggestions)
        {
            InitializeComponent();
            foreach (var s in suggestions)
                LstExperts.Items.Add(s);
            if (LstExperts.Items.Count > 0) LstExperts.SelectedIndex = 0;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (LstExperts.SelectedItem != null)
            {
                SelectedExpert = LstExperts.SelectedItem.ToString();
                this.DialogResult = true;
            }
            else
            {
                this.DialogResult = false;
            }
            this.Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}
