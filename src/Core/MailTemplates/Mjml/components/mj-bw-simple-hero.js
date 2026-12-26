const { BodyComponent } = require("mjml-core");

class MjBwSimpleHero extends BodyComponent {
  static dependencies = {
    // Tell the validator which tags are allowed as our component's parent
    "mj-column": ["mj-bw-simple-hero"],
    "mj-wrapper": ["mj-bw-simple-hero"],
    // Tell the validator which tags are allowed as our component's children
    "mj-bw-simple-hero": [],
  };

  static allowedAttributes = {};

  static defaultAttributes = {};

  render() {
    return this.renderMJML(
      `
      <mj-section
        full-width="full-width"
        background-color="#57194B"
        border-radius="4px 4px 0px 0px"
        padding="20px 20px"
      >
        <mj-column width="100%">
          <mj-image
            align="left"
            src="https://assets.jamitd.co.uk/email/v1/logo-landscape-white-line.png"
            alt="JAM IT &amp; Design"
            width="120px"
            height="66px"
            padding="10px 5px"
          ></mj-image>
        </mj-column>
      </mj-section>
    `,
    );
  }
}

module.exports = MjBwSimpleHero;
